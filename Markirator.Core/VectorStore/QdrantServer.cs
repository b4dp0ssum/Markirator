using Markirator.Core.Llm.Settings;
using Markirator.Core.VectorStore.Model;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Net.Sockets;

namespace Markirator.Core.VectorStore;

/// <summary>
/// Local Qdrant server: checks whether it is running and starts it if needed.
/// <para>
/// Checks readiness using a TCP connection to the configured address rather than a request through
/// <see cref="Qdrant.Client.QdrantClient"/>: the client maintains a gRPC channel and retries
/// when the server is down, whereas this check needs a quick yes/no answer.
/// </para>
/// </summary>
internal interface IQdrantServer
{
    Task<QdrantServerStatus> GetStatus(CancellationToken cancellationToken);

    Task<QdrantStartResult> Start(CancellationToken cancellationToken);
}

internal sealed class QdrantServer(ILlmSettings settings, ILogger<QdrantServer> logger) : IQdrantServer
{
    private const string ExecutableName = "qdrant.exe";

    /// <summary>The port responds immediately or no server is there; waiting is unlikely to help</summary>
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(1);

    /// <summary>A cold start with collection warm-up takes a significant amount of time</summary>
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(60);

    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);

    public async Task<QdrantServerStatus> GetStatus(CancellationToken cancellationToken)
    {
        var uri = settings.QdrantUri;
        var isRunning = await IsListening(uri, cancellationToken);

        return new QdrantServerStatus(isRunning, $"{uri.Host}:{uri.Port}", ResolveExecutablePath());
    }

    public async Task<QdrantStartResult> Start(CancellationToken cancellationToken)
    {
        var uri = settings.QdrantUri;

        if (await IsListening(uri, cancellationToken))
            return new QdrantStartResult(QdrantStartOutcome.AlreadyRunning, ResolveExecutablePath(), null);

        // Cannot start a server on a remote host from this machine: it is managed independently
        if (!uri.IsLoopback)
        {
            return new QdrantStartResult(
                QdrantStartOutcome.Failed,
                null,
                $"Qdrant at {uri.Host} is not local — start it on that host manually");
        }

        var executablePath = ResolveExecutablePath();
        if (executablePath is null)
            return new QdrantStartResult(QdrantStartOutcome.ExecutableNotFound, null, null);

        try
        {
            var process = StartProcess(executablePath, uri);
            if (process is null)
                return new QdrantStartResult(QdrantStartOutcome.Failed, executablePath, "Failed to start the process");

            return await WaitForStartup(process, executablePath, uri, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to start Qdrant from {ExecutablePath}", executablePath);
            return new QdrantStartResult(QdrantStartOutcome.Failed, executablePath, ex.Message);
        }
    }

    private Process? StartProcess(string executablePath, Uri uri)
    {
        var workingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory;

        var storagePath = Path.Combine(AppPaths.QdrantDataDirectory, "storage");
        var snapshotsPath = Path.Combine(AppPaths.QdrantDataDirectory, "snapshots");

        Directory.CreateDirectory(storagePath);
        Directory.CreateDirectory(snapshotsPath);

        var startInfo = new ProcessStartInfo(executablePath)
        {
            // The server looks for config\config.yaml relative to its working directory, so use
            // the executable directory rather than the directory from which the application was launched
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        // Store data in the application directory, regardless of where the server executable is located
        startInfo.Environment["QDRANT__STORAGE__STORAGE_PATH"] = storagePath;
        startInfo.Environment["QDRANT__STORAGE__SNAPSHOTS_PATH"] = snapshotsPath;
        startInfo.Environment["QDRANT__SERVICE__GRPC_PORT"] = uri.Port.ToString();
        startInfo.Environment["QDRANT__TELEMETRY_DISABLED"] = "true";

        var configPath = Path.Combine(workingDirectory, "config", "config.yaml");
        if (File.Exists(configPath))
            startInfo.ArgumentList.Add($"--config-path={configPath}");

        logger.LogInformation(
            "Starting Qdrant: {ExecutablePath} (storage: {StoragePath}, gRPC port: {Port})",
            executablePath, storagePath, uri.Port);

        return Process.Start(startInfo);
    }

    private async Task<QdrantStartResult> WaitForStartup(
        Process process,
        string executablePath,
        Uri uri,
        CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + StartupTimeout;

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (process.HasExited)
            {
                return new QdrantStartResult(
                    QdrantStartOutcome.Failed,
                    executablePath,
                    $"{ExecutableName} exited with code {process.ExitCode}");
            }

            if (await IsListening(uri, cancellationToken))
            {
                logger.LogInformation("Qdrant is listening on {Host}:{Port}", uri.Host, uri.Port);
                return new QdrantStartResult(QdrantStartOutcome.Started, executablePath, null);
            }

            if (DateTime.UtcNow >= deadline)
            {
                return new QdrantStartResult(
                    QdrantStartOutcome.Failed,
                    executablePath,
                    $"Qdrant did not start listening on {uri.Host}:{uri.Port} within {StartupTimeout.TotalSeconds:F0} s");
            }

            await Task.Delay(PollInterval, cancellationToken);
        }
    }

    private static async Task<bool> IsListening(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            using var client = new TcpClient();
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(ProbeTimeout);

            await client.ConnectAsync(uri.Host, uri.Port, timeout.Token);
            return client.Connected;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Closed port, unresolvable host, or timeout: all mean the same thing for this check
            return false;
        }
    }

    /// <summary>
    /// The configured path (server file or directory), or the standard installation locations:
    /// the <c>qdrant\</c> subdirectory next to the executable (used by Install-Models.ps1)
    /// and the application directory itself.
    /// </summary>
    private string? ResolveExecutablePath()
    {
        var configured = settings.QdrantExePath;

        if (!string.IsNullOrWhiteSpace(configured))
        {
            var resolved = AppPaths.ResolveAppRelative(configured);

            if (Directory.Exists(resolved))
                resolved = Path.Combine(resolved, ExecutableName);

            return File.Exists(resolved) ? resolved : null;
        }

        string[] candidates =
        [
            Path.Combine(AppContext.BaseDirectory, "qdrant", ExecutableName),
            Path.Combine(AppContext.BaseDirectory, ExecutableName)
        ];

        return candidates.FirstOrDefault(File.Exists);
    }
}

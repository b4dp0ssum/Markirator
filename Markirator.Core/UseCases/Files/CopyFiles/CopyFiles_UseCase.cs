using Microsoft.Extensions.Logging;

namespace Markirator.Core.UseCases.Files.CopyFiles;

internal sealed class CopyFiles_UseCase(ILogger<CopyFiles_UseCase> logger) : ICopyFiles_UseCase
{
    public async Task<CopyFiles_Result> Execute(CopyFiles_Params request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var destination = Path.GetFullPath(request.DestinationDirectory);
        if (!Directory.Exists(destination))
            throw new DirectoryNotFoundException($"Destination folder not found: {destination}");

        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var paths = request.FilePaths.Select(Path.GetFullPath).Distinct(comparer).ToArray();
        // Keep allocation state local to this batch; do not retry names already used for this file name.
        var nextSuffixes = new Dictionary<string, int>(comparer);
        var copied = 0;
        var errors = new List<string>();
        for (var i = 0; i < paths.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await CopyFileAsync(paths[i], destination, nextSuffixes, cancellationToken);
                copied++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Cannot copy file {FilePath}", paths[i]);
                errors.Add($"{paths[i]}: {ex.Message}");
            }
            request.Progress?.Report((i + 1) * 100f / paths.Length);
        }

        return new CopyFiles_Result(copied, errors.ToArray());
    }

    private async Task CopyFileAsync(string sourcePath, string destination,
        Dictionary<string, int> nextSuffixes, CancellationToken cancellationToken)
    {
        await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read,
            81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var (output, outputPath) = CreateDestination(
            destination, Path.GetFileName(sourcePath), nextSuffixes, cancellationToken);
        try
        {
            await using (output)
            {
                await source.CopyToAsync(output, cancellationToken);
            }
        }
        catch
        {
            // Only remove the file created by this operation, never a pre-existing destination.
            try
            {
                File.Delete(outputPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning(ex, "Cannot remove incomplete copy {FilePath}", outputPath);
            }
            throw;
        }
    }

    private static (FileStream Stream, string Path) CreateDestination(
        string directory, string fileName, Dictionary<string, int> nextSuffixes, CancellationToken cancellationToken)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        var extension = Path.GetExtension(fileName);
        for (var suffix = nextSuffixes.GetValueOrDefault(fileName); ; suffix++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = Path.Combine(directory, suffix == 0 ? fileName : $"{name} ({suffix}){extension}");
            try
            {
                // CreateNew also protects against another process creating the same name.
                var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
                nextSuffixes[fileName] = suffix + 1;
                return (stream, path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                && (File.Exists(path) || Directory.Exists(path)))
            {
                // A collision, including copying into the source folder: try the next name.
            }
        }
    }
}

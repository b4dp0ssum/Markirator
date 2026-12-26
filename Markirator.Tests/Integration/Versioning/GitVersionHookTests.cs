using System.Diagnostics;
using System.Xml.Linq;

namespace Markirator.Tests.Integration.Versioning;

[TestFixture]
public sealed class GitVersionHookTests
{
    private string _repository = null!;

    [SetUp]
    public async Task SetUp()
    {
        var source = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (source is not null && !File.Exists(Path.Combine(source.FullName, "MarkiratorSolution.slnx")))
        {
            source = source.Parent;
        }

        Assert.That(source, Is.Not.Null, "Cannot locate repository scripts.");

        var approvedTemp = @"C:\Users\Developer\AppData\Local\Temp\opencode";
        var tempRoot = Directory.Exists(approvedTemp) ? approvedTemp : Path.GetTempPath();
        _repository = Path.Combine(tempRoot, $"Markirator version hooks {Guid.NewGuid():N}");
        Directory.CreateDirectory(_repository);

        foreach (var directory in new[] { ".githooks", "scripts" })
        {
            var destination = Path.Combine(_repository, directory);
            Directory.CreateDirectory(destination);
            foreach (var file in Directory.GetFiles(Path.Combine(source!.FullName, directory)))
            {
                var target = Path.Combine(destination, Path.GetFileName(file));
                File.Copy(file, target);
                MakeExecutable(target);
            }
        }

        WriteVersion("1.2.3");
        File.WriteAllText(Path.Combine(_repository, "content.txt"), "initial\n");

        await Git("init", "--initial-branch=archive");
        await Git("config", "user.name", "Version hook tests");
        await Git("config", "user.email", "version-hooks@example.invalid");
        await Git("config", "commit.gpgSign", "false");
        await Git("config", "core.autocrlf", "false");
        await Git("config", "core.hooksPath", ".githooks");
        await Git("add", ".");
        await Git("commit", "-m", "Initial state");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_repository))
        {
            // Git object files can be read-only on Windows.
            foreach (var file in Directory.EnumerateFiles(_repository, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, System.IO.FileAttributes.Normal);
            }

            Directory.Delete(_repository, recursive: true);
        }
    }

    [TestCase("develop", "1.3.0")]
    [TestCase("release", "2.0.0")]
    [TestCase("master", "1.2.3")]
    [TestCase("archive", "1.2.3")]
    [TestCase("feature/example", "1.2.3")]
    [TestCase("Develop", "1.2.3")]
    [TestCase("release/example", "1.2.3")]
    public async Task CommitOnBranch_UsesConfiguredVersionRule(string branch, string expected)
    {
        // Arrange
        await Git("switch", "-C", branch);
        await StageContent("changed\n");

        // Act
        await Git("commit", "-m", "Change content");

        // Assert
        Assert.That(await CommittedVersion(), Is.EqualTo(expected));
        Assert.That(await Git("status", "--porcelain"), Is.Empty);
        Assert.That(await Git("rev-list", "--count", "HEAD"), Is.EqualTo("2"));
    }

    [TestCase("develop", "1.4.0")]
    [TestCase("release", "3.0.0")]
    public async Task ConsecutiveCommits_IncrementOncePerCommit(string branch, string expected)
    {
        // Arrange
        await Git("switch", "-c", branch);
        await CommitContent("first\n");

        // Act
        await CommitContent("second\n");

        // Assert
        Assert.That(await CommittedVersion(), Is.EqualTo(expected));
        Assert.That(await Git("status", "--porcelain"), Is.Empty);
    }

    [Test]
    public async Task DetachedHead_DoesNotChangeVersion()
    {
        // Arrange
        await Git("switch", "--detach");
        await StageContent("changed\n");

        // Act
        await Git("commit", "-m", "Detached change");

        // Assert
        Assert.That(await CommittedVersion(), Is.EqualTo("1.2.3"));
    }

    [Test]
    public async Task FailedCommitRetry_DoesNotIncrementTwice()
    {
        // Arrange
        await Git("switch", "-c", "develop");
        await StageContent("changed\n");
        var rejectingHook = Path.Combine(_repository, ".githooks", "commit-msg");
        File.WriteAllText(rejectingHook, "#!/bin/sh\nexit 1\n");
        MakeExecutable(rejectingHook);
        var rejected = await Run("git", "commit", "-m", "Rejected");
        var preparedVersion = ReadVersion(File.ReadAllText(VersionPath));
        File.Delete(rejectingHook);

        // Act
        await Git("commit", "-m", "Retry");

        // Assert
        Assert.That(rejected.ExitCode, Is.Not.EqualTo(0));
        Assert.That(preparedVersion, Is.EqualTo("1.3.0"));
        Assert.That(await CommittedVersion(), Is.EqualTo("1.3.0"));
        Assert.That(await Git("rev-list", "--count", "HEAD"), Is.EqualTo("2"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task MergeBetweenVersionedBranches_UsesHighestVersionAndIncrementsOnce(bool manualCommit)
    {
        // Arrange
        await Git("switch", "-c", "develop");
        await CommitContent("feature\n");
        await Git("switch", "-c", "release", "archive");

        // Act
        await Merge("develop", manualCommit);
        var releaseVersion = await CommittedVersion();
        await Git("switch", "develop");
        await Merge("release", manualCommit);

        // Assert
        Assert.That(releaseVersion, Is.EqualTo("2.0.0"));
        Assert.That(await CommittedVersion(), Is.EqualTo("2.1.0"));
        Assert.That((await Git("show", "-s", "--format=%P", "HEAD")).Split(' '), Has.Length.EqualTo(2));
        Assert.That(await Git("rev-list", "--count", "HEAD"), Is.EqualTo("4"));
        Assert.That(await Git("status", "--porcelain"), Is.Empty);
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task UnstagedVersionChanges_AbortWithoutOverwritingUserChanges(bool partiallyStaged)
    {
        // Arrange
        await Git("switch", "-c", "develop");
        await StageContent("changed\n");
        if (partiallyStaged)
        {
            File.AppendAllText(VersionPath, "<!-- staged comment -->\n");
            await Git("add", "Directory.Build.props");
        }

        var stagedContent = await Git("show", ":Directory.Build.props");
        File.AppendAllText(VersionPath, "<!-- unstaged comment -->\n");
        var workingContent = File.ReadAllText(VersionPath);

        // Act
        var result = await Run("git", "commit", "-m", "Must fail");

        // Assert
        Assert.That(result.ExitCode, Is.Not.EqualTo(0));
        Assert.That(result.Error, Does.Contain("unstaged changes"));
        Assert.That(File.ReadAllText(VersionPath), Is.EqualTo(workingContent));
        Assert.That(await Git("show", ":Directory.Build.props"), Is.EqualTo(stagedContent));
        Assert.That(await Git("rev-list", "--count", "HEAD"), Is.EqualTo("1"));
    }

    [Test]
    public async Task UnstagedContentChanges_AreNotAddedToCommit()
    {
        // Arrange
        await Git("switch", "-c", "develop");
        await StageContent("staged\n");
        File.AppendAllText(Path.Combine(_repository, "content.txt"), "unstaged\n");

        // Act
        await Git("commit", "-m", "Only staged changes");

        // Assert
        Assert.That(await Git("show", "HEAD:content.txt"), Is.EqualTo("staged"));
        Assert.That(await CommittedVersion(), Is.EqualTo("1.3.0"));
        Assert.That(await Git("diff", "--", "content.txt"), Does.Contain("+unstaged"));
    }

    [Test]
    public async Task CommitWithAutomaticStaging_IncludesVersionWithoutAddingUntrackedFiles()
    {
        // Arrange
        await Git("switch", "-c", "develop");
        File.WriteAllText(Path.Combine(_repository, "content.txt"), "changed\n");
        File.WriteAllText(Path.Combine(_repository, "other.txt"), "separately staged\n");

        // Act
        await Git("commit", "-a", "-m", "Tracked changes");

        // Assert
        Assert.That(await CommittedVersion(), Is.EqualTo("1.3.0"));
        Assert.That(await Git("show", "HEAD:content.txt"), Is.EqualTo("changed"));
        Assert.That(await Git("diff", "--", "Directory.Build.props"), Is.Empty);
        Assert.That(await Git("diff", "--cached", "--name-only"), Is.Empty);
        Assert.That(await Git("status", "--porcelain"), Is.EqualTo("?? other.txt"));
    }

    [Test]
    public async Task PathOnlyCommit_AbortsWithoutLeavingVersionRollbackInRealIndex()
    {
        // Arrange
        await Git("switch", "-c", "develop");
        File.WriteAllText(Path.Combine(_repository, "content.txt"), "changed\n");
        File.WriteAllText(Path.Combine(_repository, "other.txt"), "separately staged\n");
        await Git("add", "other.txt");

        // Act
        var result = await Run("git", "commit", "--only", "-m", "Selected file", "--", "content.txt");

        // Assert
        Assert.That(result.ExitCode, Is.Not.EqualTo(0));
        Assert.That(result.Error, Does.Contain("Path-only commits are not supported"));
        Assert.That(await CommittedVersion(), Is.EqualTo("1.2.3"));
        Assert.That(await Git("diff", "--", "Directory.Build.props"), Is.Empty);
        Assert.That(await Git("diff", "--cached", "--name-only"), Is.EqualTo("other.txt"));
    }

    [Test]
    public async Task IntroducingVersionFile_UsesPreviousDefaultVersion()
    {
        // Arrange
        await Git("rm", "Directory.Build.props");
        await Git("commit", "-m", "History without explicit version");
        await Git("switch", "-c", "develop");
        WriteVersion("1.0.0");
        await Git("add", "Directory.Build.props");

        // Act
        await Git("commit", "-m", "Introduce versioning");

        // Assert
        Assert.That(await CommittedVersion(), Is.EqualTo("1.1.0"));
        Assert.That(await Git("status", "--porcelain"), Is.Empty);
    }

    [TestCase("develop", "not-a-version")]
    [TestCase("develop", "1.65535.0")]
    [TestCase("develop", "1.65534.0")]
    [TestCase("release", "65534.0.0")]
    public async Task InvalidOrOverflowingVersion_AbortsCommit(string branch, string version)
    {
        // Arrange
        WriteVersion(version);
        await Git("add", "Directory.Build.props");
        await Git("commit", "-m", "Set base version");
        await Git("switch", "-c", branch);
        await StageContent("changed\n");
        var originalContent = File.ReadAllText(VersionPath);

        // Act
        var result = await Run("git", "commit", "-m", "Must fail");

        // Assert
        Assert.That(result.ExitCode, Is.Not.EqualTo(0));
        Assert.That(File.ReadAllText(VersionPath), Is.EqualTo(originalContent));
        Assert.That(await Git("rev-list", "--count", "HEAD"), Is.EqualTo("2"));
    }

    [Test]
    public async Task UnexpectedManualVersion_AbortsWithoutOverwritingIt()
    {
        // Arrange
        await Git("switch", "-c", "develop");
        WriteVersion("9.0.0");
        await Git("add", "Directory.Build.props");

        // Act
        var result = await Run("git", "commit", "-m", "Unexpected version");

        // Assert
        Assert.That(result.ExitCode, Is.Not.EqualTo(0));
        Assert.That(result.Error, Does.Contain("Unexpected staged version"));
        Assert.That(ReadVersion(File.ReadAllText(VersionPath)), Is.EqualTo("9.0.0"));
    }

    [Test]
    public async Task EmptyCommit_DoesNotCreateVersionOnlyCommit()
    {
        // Arrange
        await Git("switch", "-c", "develop");

        // Act
        var result = await Run("git", "commit", "-m", "No changes");

        // Assert
        Assert.That(result.ExitCode, Is.Not.EqualTo(0));
        Assert.That(await CommittedVersion(), Is.EqualTo("1.2.3"));
        Assert.That(await Git("status", "--porcelain"), Is.Empty);
    }

    private string VersionPath => Path.Combine(_repository, "Directory.Build.props");

    private void WriteVersion(string version)
    {
        File.WriteAllText(VersionPath, $"<Project>\n  <PropertyGroup>\n    <Version>{version}</Version>\n  </PropertyGroup>\n</Project>\n");
    }

    private static string ReadVersion(string content)
    {
        return XDocument.Parse(content).Root!.Element("PropertyGroup")!.Element("Version")!.Value;
    }

    private async Task<string> CommittedVersion()
    {
        var content = await Git("show", "HEAD:Directory.Build.props");
        return ReadVersion(content);
    }

    private async Task StageContent(string content)
    {
        File.WriteAllText(Path.Combine(_repository, "content.txt"), content);
        await Git("add", "content.txt");
    }

    private async Task CommitContent(string content)
    {
        await StageContent(content);
        await Git("commit", "-m", "Change content");
    }

    private async Task Merge(string branch, bool manualCommit)
    {
        if (manualCommit)
        {
            await Git("merge", "--no-ff", "--no-commit", branch);
            await Git("commit", "-m", $"Merge {branch}");
            return;
        }

        var result = await Run("git", "merge", "--no-ff", "-m", $"Merge {branch}", branch);
        Assert.That(result.ExitCode, Is.Not.EqualTo(0));
        Assert.That(result.Error, Does.Contain("merge prepared; run 'git commit'"));

        await Git("commit", "-m", $"Merge {branch}");
    }

    private async Task<string> Git(params string[] arguments)
    {
        var result = await Run("git", arguments);
        Assert.That(result.ExitCode, Is.Zero, $"git {string.Join(' ', arguments)}\n{result.Output}\n{result.Error}");
        return result.Output.Trim();
    }

    private async Task<CommandResult> Run(string executable, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            WorkingDirectory = _repository,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Keep real repository indexes, hooks, user configuration and signing out of tests.
        foreach (var key in startInfo.Environment.Keys.Where(key => key.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToArray())
        {
            startInfo.Environment.Remove(key);
        }

        startInfo.Environment["GIT_CONFIG_NOSYSTEM"] = "1";
        startInfo.Environment["GIT_CONFIG_GLOBAL"] = Path.Combine(_repository, ".gitconfig-tests");
        startInfo.Environment["GIT_TERMINAL_PROMPT"] = "0";
        startInfo.Environment["GIT_MERGE_AUTOEDIT"] = "no";

        using var process = Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync();
            throw;
        }

        return new CommandResult(process.ExitCode, await output, await error);
    }

    private static void MakeExecutable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private sealed record CommandResult(int ExitCode, string Output, string Error);
}

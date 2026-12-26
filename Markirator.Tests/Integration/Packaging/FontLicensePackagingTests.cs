using System.Diagnostics;
using System.IO.Compression;
using System.Text.Json;

namespace Markirator.Tests.Integration.Packaging;

[TestFixture]
public sealed class FontLicensePackagingTests
{
    private string _repository = null!;
    private string _temporaryDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        var source = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (source is not null && !File.Exists(Path.Combine(source.FullName, "MarkiratorSolution.slnx")))
        {
            source = source.Parent;
        }

        Assert.That(source, Is.Not.Null, "Cannot locate repository font notices and release scripts.");
        _repository = source!.FullName;

        var approvedTemp = @"C:\Users\Developer\AppData\Local\Temp\opencode";
        var tempRoot = Directory.Exists(approvedTemp) ? approvedTemp : Path.GetTempPath();
        _temporaryDirectory = Path.Combine(tempRoot, $"Markirator font licenses {Guid.NewGuid():N}");
        Directory.CreateDirectory(_temporaryDirectory);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_temporaryDirectory))
        {
            Directory.Delete(_temporaryDirectory, recursive: true);
        }
    }

    [Test]
    public async Task CheckedInFontNotices_ArePreservedInPublishDirectoryAndZip()
    {
        // Arrange
        var sourceDirectory = Path.Combine(_repository, "licenses", "fonts");
        var publishDirectory = Path.Combine(_temporaryDirectory, "publish");
        var archivePath = Path.Combine(_temporaryDirectory, "release.zip");
        var sourceFiles = Directory.GetFiles(sourceDirectory, "*", SearchOption.AllDirectories);

        // Act
        var result = await CopyFontLicenses(sourceDirectory, publishDirectory);
        Assert.That(result.ExitCode, Is.Zero, result.Error);
        ZipFile.CreateFromDirectory(publishDirectory, archivePath);

        // Assert
        using var archive = ZipFile.OpenRead(archivePath);
        Assert.That(archive.Entries, Has.Count.EqualTo(sourceFiles.Length));

        foreach (var sourceFile in sourceFiles)
        {
            var relativePath = Path.GetRelativePath(sourceDirectory, sourceFile);
            var packagedFile = Path.Combine(publishDirectory, "licenses", "fonts", relativePath);
            var expectedBytes = await File.ReadAllBytesAsync(sourceFile);
            var packagedBytes = await File.ReadAllBytesAsync(packagedFile);
            Assert.That(packagedBytes, Is.EqualTo(expectedBytes), relativePath);

            var entryPath = $"licenses/fonts/{relativePath.Replace('\\', '/')}";
            var entry = archive.GetEntry(entryPath);
            Assert.That(entry, Is.Not.Null, entryPath);

            await using var entryStream = entry!.Open();
            using var contents = new MemoryStream();
            await entryStream.CopyToAsync(contents);
            Assert.That(contents.ToArray(), Is.EqualTo(expectedBytes), entryPath);
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task MissingOrEmptyFontNotice_FailsBeforeCopyingAnyFiles(bool createEmptyFile)
    {
        // Arrange
        var sourceDirectory = Path.Combine(_temporaryDirectory, "source");
        var publishDirectory = Path.Combine(_temporaryDirectory, "publish");
        var glyphDirectory = Path.Combine(sourceDirectory, "glyphs");
        Directory.CreateDirectory(glyphDirectory);
        await File.WriteAllTextAsync(Path.Combine(sourceDirectory, "README.md"), "Font notices");
        var manifest = JsonSerializer.Serialize(new
        {
            files = new[] { new { path = "glyphs/Required-LICENSE.txt" } }
        });
        await File.WriteAllTextAsync(Path.Combine(sourceDirectory, "sources.json"), manifest);
        if (createEmptyFile)
        {
            await File.WriteAllTextAsync(Path.Combine(glyphDirectory, "Required-LICENSE.txt"), "");
        }

        // Act
        var result = await CopyFontLicenses(sourceDirectory, publishDirectory);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.Not.Zero);
            Assert.That(result.Error, Does.Contain("Font license file is missing or empty"));
            Assert.That(Directory.Exists(publishDirectory), Is.False);
        });
    }

    [Test]
    public async Task MissingFontManifest_FailsWithClearError()
    {
        // Arrange
        var sourceDirectory = Path.Combine(_temporaryDirectory, "source");
        var publishDirectory = Path.Combine(_temporaryDirectory, "publish");
        Directory.CreateDirectory(sourceDirectory);

        // Act
        var result = await CopyFontLicenses(sourceDirectory, publishDirectory);

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.Not.Zero);
            Assert.That(result.Error, Does.Contain("Font license manifest is missing"));
            Assert.That(Directory.Exists(publishDirectory), Is.False);
        });
    }

    private async Task<CommandResult> CopyFontLicenses(
        string sourceDirectory,
        string publishDirectory)
    {
        var startInfo = new ProcessStartInfo("pwsh")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in new[]
        {
            "-NoProfile",
            "-File",
            Path.Combine(_repository, "scripts", "copy-font-licenses.ps1"),
            "-SourceDirectory",
            sourceDirectory,
            "-PublishDirectory",
            publishDirectory
        })
        {
            startInfo.ArgumentList.Add(argument);
        }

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

    private sealed record CommandResult(
        int ExitCode,
        string Output,
        string Error);
}

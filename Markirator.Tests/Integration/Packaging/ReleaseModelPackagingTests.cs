using System.Diagnostics;
using System.IO.Compression;

namespace Markirator.Tests.Integration.Packaging;

[TestFixture]
public sealed class ReleaseModelPackagingTests
{
    private string _temporaryDirectory = null!;

    [SetUp]
    public void SetUp()
    {
        var repository = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (repository is not null && !File.Exists(Path.Combine(repository.FullName, "MarkiratorSolution.slnx")))
        {
            repository = repository.Parent;
        }

        Assert.That(repository, Is.Not.Null, "Cannot locate repository release scripts.");

        var approvedTemp = @"C:\Users\Developer\AppData\Local\Temp\opencode";
        var tempRoot = Directory.Exists(approvedTemp) ? approvedTemp : Path.GetTempPath();
        _temporaryDirectory = Path.Combine(tempRoot, $"Markirator model packaging {Guid.NewGuid():N}");
        Directory.CreateDirectory(_temporaryDirectory);

        foreach (var relativePath in new[]
        {
            "build-release.ps1",
            "LICENSE",
            "README.md",
            "Install-Models.ps1",
            "scripts/copy-font-licenses.ps1"
        })
        {
            CopyFixtureFile(repository!.FullName, relativePath);
        }

        foreach (var source in Directory.GetFiles(
            Path.Combine(repository!.FullName, "licenses", "fonts"),
            "*",
            SearchOption.AllDirectories))
        {
            CopyFixtureFile(repository.FullName, Path.GetRelativePath(repository.FullName, source));
        }

        Directory.CreateDirectory(Path.Combine(_temporaryDirectory, "models", "nested"));
        File.WriteAllText(Path.Combine(_temporaryDirectory, "models", "nested", "model.onnx"), "Model fixture");
        File.WriteAllText(Path.Combine(_temporaryDirectory, "harness.ps1"), Harness);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_temporaryDirectory))
        {
            Directory.Delete(_temporaryDirectory, recursive: true);
        }
    }

    [TestCase("include", "", true)]
    [TestCase("exclude", "", false)]
    [TestCase("prompt", "y", true)]
    [TestCase("prompt", "YES", true)]
    [TestCase("prompt", "n", false)]
    [TestCase("prompt", "no", false)]
    [TestCase("prompt", "", false)]
    [TestCase("prompt", "invalid|y", true)]
    public async Task ModelSelection_ControlsZipWithoutChangingPublishedOrSourceModels(
        string mode,
        string answers,
        bool expectedModels)
    {
        // Arrange
        var outputDirectory = Path.Combine(_temporaryDirectory, "output");

        // Act
        var result = await RunRelease(mode, answers);

        // Assert
        Assert.That(result.ExitCode, Is.Zero, result.Output + result.Error);
        using var archive = ZipFile.OpenRead(Directory.GetFiles(outputDirectory, "*.zip").Single());
        var entries = archive.Entries
            .Select(entry => entry.FullName.Replace('\\', '/'))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(entries.Contains("models/nested/model.onnx"), Is.EqualTo(expectedModels));
            Assert.That(entries.Any(entry => entry.StartsWith("models/")), Is.EqualTo(expectedModels));
            Assert.That(entries, Does.Contain("Markirator.App.exe"));
            Assert.That(entries, Does.Contain("models-info.txt"));
            Assert.That(entries, Does.Contain("runtimes/native.dll"));
            Assert.That(entries, Does.Contain("Install-Models.ps1"));
            Assert.That(entries, Does.Contain("LICENSE"));
            Assert.That(entries, Does.Contain("licenses/fonts/README.md"));
            Assert.That(File.ReadAllText(Path.Combine(outputDirectory, "publish", "models", "nested", "model.onnx")),
                Is.EqualTo("Model fixture"));
            Assert.That(File.ReadAllText(Path.Combine(_temporaryDirectory, "models", "nested", "model.onnx")),
                Is.EqualTo("Model fixture"));
            Assert.That(result.Output.Contains("MODEL_PROMPT"), Is.EqualTo(mode == "prompt"));
        });
    }

    [Test]
    public async Task SkipArchive_PreservesModelsWithoutPrompting()
    {
        // Arrange
        var outputDirectory = Path.Combine(_temporaryDirectory, "output");

        // Act
        var result = await RunRelease(mode: "skip", answers: "");

        // Assert
        Assert.Multiple(() =>
        {
            Assert.That(result.ExitCode, Is.Zero, result.Output + result.Error);
            Assert.That(result.Output, Does.Not.Contain("MODEL_PROMPT"));
            Assert.That(Directory.GetFiles(outputDirectory, "*.zip"), Is.Empty);
            Assert.That(File.Exists(Path.Combine(outputDirectory, "publish", "models", "nested", "model.onnx")), Is.True);
        });
    }

    private void CopyFixtureFile(string repository, string relativePath)
    {
        var destination = Path.Combine(_temporaryDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(Path.Combine(repository, relativePath), destination);
    }

    private async Task<CommandResult> RunRelease(string mode, string answers)
    {
        var startInfo = new ProcessStartInfo("pwsh")
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in new[]
        {
            "-NoProfile",
            "-NonInteractive",
            "-File",
            Path.Combine(_temporaryDirectory, "harness.ps1"),
            "-Mode",
            mode,
            "-Answers",
            answers
        })
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)!;
        process.StandardInput.Close();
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

    private const string Harness = """
        param([string]$Mode, [string]$Answers)
        $ErrorActionPreference = 'Stop'
        $global:modelPackagingAnswers = [System.Collections.Generic.Queue[string]]::new()
        foreach ($answer in $Answers.Split('|')) { $global:modelPackagingAnswers.Enqueue($answer) }
        function Read-Host {
            param([string]$Prompt)
            if ($Mode -ne 'prompt') { throw 'Unexpected model prompt.' }
            Write-Host "MODEL_PROMPT: $Prompt"
            if ($global:modelPackagingAnswers.Count -eq 0) { throw 'No more test answers.' }
            return $global:modelPackagingAnswers.Dequeue()
        }
        function dotnet {
            if ($args[0] -eq 'msbuild') {
                '1.0.0'
            } elseif ($args[0] -eq 'publish') {
                $output = $args[[array]::IndexOf($args, '-o') + 1]
                foreach ($name in @('Markirator.App.exe', 'appsettings.json', 'nlog.config', 'models-info.txt')) {
                    [System.IO.File]::WriteAllText((Join-Path $output $name), 'Publish fixture')
                }
                New-Item -ItemType Directory -Path (Join-Path $output 'runtimes') | Out-Null
                [System.IO.File]::WriteAllText((Join-Path $output 'runtimes/native.dll'), 'Native fixture')
                Copy-Item (Join-Path $PSScriptRoot 'models') -Destination $output -Recurse
            } else {
                throw 'Unexpected dotnet invocation.'
            }
            $global:LASTEXITCODE = 0
        }
        $parameters = @{ OutputPath = (Join-Path $PSScriptRoot 'output') }
        switch ($Mode) {
            'include' { $parameters.IncludeModels = $true }
            'exclude' { $parameters.IncludeModels = $false }
            'skip' { $parameters.SkipArchive = $true }
        }
        & (Join-Path $PSScriptRoot 'build-release.ps1') @parameters
        """;
}

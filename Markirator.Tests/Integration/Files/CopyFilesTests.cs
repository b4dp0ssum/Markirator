using Markirator.Core;
using Markirator.Core.UseCases;
using Markirator.Core.UseCases.Files.CopyFiles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Markirator.Tests.Integration.Files;

[TestFixture]
public class CopyFilesTests
{
    private string _folder = null!;
    private string _destination = null!;
    private CopyFiles_UseCase _useCase = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Path.Combine(Path.GetTempPath(), "opencode", $"markirator_copy_{Guid.NewGuid():N}");
        _destination = Path.Combine(_folder, "destination");
        Directory.CreateDirectory(_destination);
        _useCase = new CopyFiles_UseCase(NullLogger<CopyFiles_UseCase>.Instance);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public async Task SelectedFiles_CopiesOnlyRequestedFilesAndReportsProgress()
    {
        // Arrange
        var first = CreateFile("a/photo.jpg", "first image");
        var second = CreateFile("b/video.mp4", "video bytes");
        CreateFile("a/unselected.jpg", "not selected");
        var progress = Substitute.For<IProgress<float>>();

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([first, second], _destination, progress),
            CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(2));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(Directory.GetFiles(_destination).Select(Path.GetFileName),
            Is.EquivalentTo(new[] { "photo.jpg", "video.mp4" }));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo.jpg")), Is.EqualTo("first image"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "video.mp4")), Is.EqualTo("video bytes"));
        Assert.That(File.ReadAllText(first), Is.EqualTo("first image"));
        Assert.That(File.ReadAllText(second), Is.EqualTo("video bytes"));
        Received.InOrder(() =>
        {
            progress.Report(50f);
            progress.Report(100f);
        });
    }

    [TestCase("photo.jpg", "photo (1).jpg", "photo (2).jpg")]
    [TestCase("README", "README (1)", "README (2)")]
    public async Task ExistingNamesAndSameNamedSources_CreatesNumberedCopiesWithoutOverwriting(
        string fileName, string firstCopyName, string secondCopyName)
    {
        // Arrange
        var first = CreateFile($"a/{fileName}", "first");
        var second = CreateFile($"b/{fileName}", "second");
        var existing = CreateFile($"destination/{fileName}", "existing");

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([first, second], _destination),
            CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(2));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(File.ReadAllText(existing), Is.EqualTo("existing"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, firstCopyName)), Is.EqualTo("first"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, secondCopyName)), Is.EqualTo("second"));
    }

    [Test]
    public async Task SameNamedBatch_DoesNotRevisitEarlierSuffixes()
    {
        // Arrange
        const int count = 128;
        var sources = Enumerable.Range(0, count)
            .Select(i => CreateFile($"source-{i}/photo.jpg", $"image {i}")).ToArray();
        var allocatedNames = new List<string>();
        var progress = Substitute.For<IProgress<float>>();
        progress.When(x => x.Report(Arg.Any<float>())).Do(_ =>
        {
            var copy = Directory.GetFiles(_destination).Single();
            allocatedNames.Add(Path.GetFileName(copy));
            // Removing previous copies makes a restart from suffix zero observable without timing assertions.
            File.Delete(copy);
        });

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params(sources, _destination, progress),
            CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(count));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(allocatedNames, Is.EqualTo(Enumerable.Range(0, count)
            .Select(i => i == 0 ? "photo.jpg" : $"photo ({i}).jpg")));
    }

    [Test]
    public async Task CachedSuffixOccupiedByAnotherWriter_RetriesWithoutOverwriting()
    {
        // Arrange
        var first = CreateFile("a/photo.jpg", "first");
        var second = CreateFile("b/photo.jpg", "second");
        var third = CreateFile("c/photo.jpg", "third");
        var progress = Substitute.For<IProgress<float>>();
        var completed = 0;
        progress.When(x => x.Report(Arg.Any<float>())).Do(_ =>
        {
            completed++;
            if (completed == 1)
                CreateFile("destination/photo (1).jpg", "external");
            else if (completed == 2)
                Directory.CreateDirectory(Path.Combine(_destination, "photo (3).jpg"));
        });

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([first, second, third], _destination, progress),
            CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(3));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo.jpg")), Is.EqualTo("first"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo (1).jpg")), Is.EqualTo("external"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo (2).jpg")), Is.EqualTo("second"));
        Assert.That(Directory.Exists(Path.Combine(_destination, "photo (3).jpg")), Is.True);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo (4).jpg")), Is.EqualTo("third"));
    }

    [Test]
    public async Task DifferentFileNames_KeepIndependentSuffixSequences()
    {
        // Arrange
        var sources = new[]
        {
            CreateFile("a/photo.jpg", "jpg first"),
            CreateFile("a/photo.png", "png first"),
            CreateFile("a/other.jpg", "other first"),
            CreateFile("b/photo.jpg", "jpg second"),
            CreateFile("b/photo.png", "png second"),
            CreateFile("b/other.jpg", "other second")
        };

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params(sources, _destination), CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(6));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(Directory.GetFiles(_destination).Select(Path.GetFileName), Is.EquivalentTo(new[]
        {
            "photo.jpg", "photo.png", "other.jpg", "photo (1).jpg", "photo (1).png", "other (1).jpg"
        }));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo (1).jpg")), Is.EqualTo("jpg second"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo (1).png")), Is.EqualTo("png second"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "other (1).jpg")), Is.EqualTo("other second"));
    }

    [Test]
    public async Task SeparateExecutions_ResetSuffixCache()
    {
        // Arrange
        var source = CreateFile("source/photo.jpg", "image");
        await _useCase.Execute(new CopyFiles_Params([source], _destination), CancellationToken.None);
        File.Delete(Path.Combine(_destination, "photo.jpg"));

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([source], _destination), CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(1));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(Directory.GetFiles(_destination).Select(Path.GetFileName), Is.EqualTo(new[] { "photo.jpg" }));
    }

    [Test]
    public async Task DestinationIsSourceFolder_CreatesCopyAndPreservesOriginal()
    {
        // Arrange
        var source = CreateFile("destination/photo.jpg", "original");

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([source], _destination), CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(1));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(File.ReadAllText(source), Is.EqualTo("original"));
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo (1).jpg")), Is.EqualTo("original"));
    }

    [Test]
    public async Task DestinationNameIsDirectory_SkipsOccupiedName()
    {
        // Arrange
        var source = CreateFile("source/photo.jpg", "image");
        Directory.CreateDirectory(Path.Combine(_destination, "photo.jpg"));

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([source], _destination), CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(1));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(Directory.Exists(Path.Combine(_destination, "photo.jpg")), Is.True);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo (1).jpg")), Is.EqualTo("image"));
    }

    [Test]
    public async Task RepeatedSourcePaths_CopiesPhysicalFileOnce()
    {
        // Arrange
        var source = CreateFile("source/photo.jpg", "image");
        var samePath = Path.Combine(_folder, "source", "..", "source", "photo.jpg");
        var caseVariant = OperatingSystem.IsWindows() ? source.ToUpperInvariant() : source;

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([source, samePath, caseVariant], _destination),
            CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(1));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(Directory.GetFiles(_destination), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task MissingSource_ReportsErrorAndContinuesCopying()
    {
        // Arrange
        var missing = Path.Combine(_folder, "missing.jpg");
        var valid = CreateFile("source/photo.jpg", "image");

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([missing, valid], _destination),
            CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(1));
        Assert.That(result.Errors, Has.Length.EqualTo(1));
        Assert.That(result.Errors[0], Does.Contain(missing));
        Assert.That(File.Exists(Path.Combine(_destination, "missing.jpg")), Is.False);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo.jpg")), Is.EqualTo("image"));
    }

    [Test]
    public async Task LockedSource_ReportsErrorWithoutCreatingDestination()
    {
        // Arrange
        var source = CreateFile("source/photo.jpg", "image");
        using var locked = new FileStream(source, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        // Act
        var result = await _useCase.Execute(new CopyFiles_Params([source], _destination), CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.Zero);
        Assert.That(result.Errors, Has.Length.EqualTo(1));
        Assert.That(result.Errors[0], Does.Contain(source));
        Assert.That(Directory.GetFiles(_destination), Is.Empty);
    }

    [Test]
    public void CancellationBeforeCopy_DoesNotCreateFiles()
    {
        // Arrange
        var source = CreateFile("source/photo.jpg", "image");
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        var exception = Assert.ThrowsAsync<OperationCanceledException>(() =>
            _useCase.Execute(new CopyFiles_Params([source], _destination), cts.Token));

        // Assert
        Assert.That(exception, Is.Not.Null);
        Assert.That(Directory.GetFiles(_destination), Is.Empty);
        Assert.That(File.ReadAllText(source), Is.EqualTo("image"));
    }

    [Test]
    public void CancellationBetweenFiles_KeepsCompletedCopyAndDoesNotStartNext()
    {
        // Arrange
        var first = CreateFile("source/first.jpg", "first");
        var second = CreateFile("source/second.jpg", "second");
        using var cts = new CancellationTokenSource();
        var progress = Substitute.For<IProgress<float>>();
        progress.When(x => x.Report(Arg.Any<float>())).Do(_ => cts.Cancel());

        // Act
        var exception = Assert.ThrowsAsync<OperationCanceledException>(() =>
            _useCase.Execute(new CopyFiles_Params([first, second], _destination, progress), cts.Token));

        // Assert
        Assert.That(exception, Is.Not.Null);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "first.jpg")), Is.EqualTo("first"));
        Assert.That(File.Exists(Path.Combine(_destination, "second.jpg")), Is.False);
        Assert.That(File.ReadAllText(second), Is.EqualTo("second"));
    }

    [Test]
    public void MissingDestination_RejectsRequestWithoutChangingSource()
    {
        // Arrange
        var source = CreateFile("source/photo.jpg", "image");
        var missing = Path.Combine(_folder, "missing-destination");

        // Act
        var exception = Assert.ThrowsAsync<DirectoryNotFoundException>(() =>
            _useCase.Execute(new CopyFiles_Params([source], missing), CancellationToken.None));

        // Assert
        Assert.That(exception, Is.Not.Null);
        Assert.That(Directory.Exists(missing), Is.False);
        Assert.That(File.ReadAllText(source), Is.EqualTo("image"));
    }

    [Test]
    public async Task EmptySelection_DoesNotCreateFiles()
    {
        // Arrange
        var request = new CopyFiles_Params([], _destination);

        // Act
        var result = await _useCase.Execute(request, CancellationToken.None);

        // Assert
        Assert.That(result.CopiedCount, Is.Zero);
        Assert.That(result.Errors, Is.Empty);
        Assert.That(Directory.GetFiles(_destination), Is.Empty);
    }

    [Test]
    public async Task ServiceFacade_ResolvesRegisteredCopyUseCase()
    {
        // Arrange
        var source = CreateFile("source/photo.jpg", "image");
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddUseCases();
        services.AddSingleton<IMarkiratorService, MarkiratorService>();
        using var provider = services.BuildServiceProvider();
        var service = provider.GetRequiredService<IMarkiratorService>();

        // Act
        var result = await service.CopyFiles(new CopyFiles_Params([source], _destination));

        // Assert
        Assert.That(result.CopiedCount, Is.EqualTo(1));
        Assert.That(result.Errors, Is.Empty);
        Assert.That(File.ReadAllText(Path.Combine(_destination, "photo.jpg")), Is.EqualTo("image"));
    }

    private string CreateFile(string relativePath, string contents)
    {
        var path = Path.GetFullPath(Path.Combine(_folder, relativePath));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, contents);
        return path;
    }
}

using Avalonia.Platform.Storage;
using Markirator.App.Services;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class PathPickerTests
{
    [Test]
    public async Task PickFile_PassesOptionsAndReturnsLocalPath()
    {
        // Arrange
        var provider = Substitute.For<IStorageProvider>();
        var file = Substitute.For<IStorageFile>();
        file.Path.Returns(new Uri(@"C:\models\vision.onnx"));
        provider.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>())
            .Returns(Task.FromResult<IReadOnlyList<IStorageFile>>([file]));
        var picker = new PathPicker(() => provider);

        // Act
        var path = await picker.PickFileAsync("Choose model", "ONNX", ["*.onnx"]);

        // Assert
        Assert.That(path, Is.EqualTo(@"C:\models\vision.onnx"));
        await provider.Received(1).OpenFilePickerAsync(Arg.Is<FilePickerOpenOptions>(options =>
            options.Title == "Choose model" && !options.AllowMultiple &&
            options.FileTypeFilter!.Single().Name == "ONNX" &&
            options.FileTypeFilter!.Single().Patterns!.SequenceEqual(new[] { "*.onnx" })));
        file.Received(1).Dispose();
    }

    [Test]
    public async Task PickFolder_PassesOptionsAndReturnsLocalPath()
    {
        // Arrange
        var provider = Substitute.For<IStorageProvider>();
        var folder = Substitute.For<IStorageFolder>();
        folder.Path.Returns(new Uri(@"C:\photos"));
        provider.OpenFolderPickerAsync(Arg.Any<FolderPickerOpenOptions>())
            .Returns(Task.FromResult<IReadOnlyList<IStorageFolder>>([folder]));
        var picker = new PathPicker(() => provider);

        // Act
        var path = await picker.PickFolderAsync("Choose gallery");

        // Assert
        Assert.That(path, Is.EqualTo(@"C:\photos"));
        await provider.Received(1).OpenFolderPickerAsync(Arg.Is<FolderPickerOpenOptions>(options =>
            options.Title == "Choose gallery" && !options.AllowMultiple));
        folder.Received(1).Dispose();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task CancelNativePicker_ReturnsNull(bool folder)
    {
        // Arrange
        var provider = Substitute.For<IStorageProvider>();
        provider.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>())
            .Returns(Task.FromResult<IReadOnlyList<IStorageFile>>([]));
        provider.OpenFolderPickerAsync(Arg.Any<FolderPickerOpenOptions>())
            .Returns(Task.FromResult<IReadOnlyList<IStorageFolder>>([]));
        var picker = new PathPicker(() => provider);

        // Act
        var path = folder ? await picker.PickFolderAsync("Folder") : await picker.PickFileAsync("File", "All", ["*"]);

        // Assert
        Assert.That(path, Is.Null);
    }

    [Test]
    public async Task NonLocalFile_ReturnsNullAndDisposesHandle()
    {
        // Arrange
        var provider = Substitute.For<IStorageProvider>();
        var file = Substitute.For<IStorageFile>();
        file.Path.Returns(new Uri("content://documents/model"));
        provider.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>())
            .Returns(Task.FromResult<IReadOnlyList<IStorageFile>>([file]));
        var picker = new PathPicker(() => provider);

        // Act
        var path = await picker.PickFileAsync("File", "All", ["*"]);

        // Assert
        Assert.That(path, Is.Null);
        file.Received(1).Dispose();
    }

    [Test]
    public async Task NoMainWindow_ReturnsNull()
    {
        // Arrange
        var picker = new PathPicker(() => null);

        // Act
        var file = await picker.PickFileAsync("File", "All", ["*"]);
        var folder = await picker.PickFolderAsync("Folder");

        // Assert
        Assert.That(file, Is.Null);
        Assert.That(folder, Is.Null);
    }

    [Test]
    public void CancelBeforeOpening_DoesNotOpenNativePicker()
    {
        // Arrange
        var provider = Substitute.For<IStorageProvider>();
        var picker = new PathPicker(() => provider);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act
        var pick = () => picker.PickFileAsync("File", "All", ["*"], cts.Token);

        // Assert
        Assert.ThrowsAsync<OperationCanceledException>(async () => await pick());
        Assert.That(provider.ReceivedCalls(), Is.Empty);
    }

    [Test]
    public async Task CancelWhileNativePickerIsOpen_DisposesResultAndReportsCancellation()
    {
        // Arrange
        var provider = Substitute.For<IStorageProvider>();
        var file = Substitute.For<IStorageFile>();
        var completion = new TaskCompletionSource<IReadOnlyList<IStorageFile>>();
        provider.OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>()).Returns(completion.Task);
        var picker = new PathPicker(() => provider);
        using var cts = new CancellationTokenSource();
        var pending = picker.PickFileAsync("File", "All", ["*"], cts.Token);

        // Act
        cts.Cancel();
        completion.SetResult([file]);

        // Assert
        Assert.ThrowsAsync<OperationCanceledException>(async () => await pending);
        file.Received(1).Dispose();
        await provider.Received(1).OpenFilePickerAsync(Arg.Any<FilePickerOpenOptions>());
    }
}

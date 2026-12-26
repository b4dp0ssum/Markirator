using CommunityToolkit.Mvvm.Input;
using Markirator.App.Services;
using Markirator.App.ViewModels;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.ViewModels.Settings;
using Markirator.App.ViewModels.Tagging;
using Markirator.Core;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class DialogPathPickerTests
{
    [TestCase("wd-model")]
    [TestCase("wd-tags")]
    [TestCase("yolo")]
    [TestCase("clip")]
    [TestCase("gallery")]
    [TestCase("settings-wd")]
    [TestCase("settings-tags")]
    [TestCase("settings-yolo")]
    [TestCase("settings-clip")]
    [TestCase("settings-ffmpeg")]
    [TestCase("settings-qdrant")]
    [TestCase("settings-db")]
    [TestCase("settings-images")]
    [TestCase("settings-backups")]
    public async Task BrowsePath_UsesInjectedPickerAndPreservesValueOnCancel(string scenario)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var picker = Substitute.For<IPathPicker>();
        var service = Substitute.For<IMarkiratorService>();
        var (command, get, set, patterns) = Create(scenario, service, configuration, picker);
        set(@"C:\original");
        picker.PickFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(@"C:\selected"));
        picker.PickFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(@"C:\selected"));

        // Act
        await command.ExecuteAsync(null);

        // Assert
        Assert.That(get(), Is.EqualTo(@"C:\selected"));
        if (patterns == null)
            await picker.Received(1).PickFolderAsync(Arg.Is<string>(title => !string.IsNullOrEmpty(title)),
                Arg.Any<CancellationToken>());
        else
            await picker.Received(1).PickFileAsync(Arg.Is<string>(title => !string.IsNullOrEmpty(title)),
                Arg.Any<string>(), Arg.Is<string[]>(value => value.SequenceEqual(patterns)), Arg.Any<CancellationToken>());

        // Act
        picker.PickFileAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string[]>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        picker.PickFolderAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        await command.ExecuteAsync(null);

        // Assert
        Assert.That(get(), Is.EqualTo(@"C:\selected"), "Cancelling the picker must not clear the current path.");
    }

    private static (IAsyncRelayCommand Command, Func<string> Get, Action<string> Set, string[]? Patterns) Create(
        string scenario, IMarkiratorService service, IConfigurationRoot configuration, IPathPicker picker)
    {
        if (scenario.StartsWith("wd-", StringComparison.Ordinal))
        {
            var vm = new AutoTagDialogViewModel(service, configuration, picker);
            return scenario == "wd-model"
                ? (vm.BrowseModelPathCommand, () => vm.ModelPath, value => vm.ModelPath = value, ["*.onnx"])
                : (vm.BrowseTagsPathCommand, () => vm.TagsPath, value => vm.TagsPath = value, ["*.csv", "*.txt"]);
        }
        if (scenario == "yolo")
        {
            var vm = new YoloTagDialogViewModel(service, configuration, picker);
            return (vm.BrowseModelPathCommand, () => vm.ModelPath, value => vm.ModelPath = value, ["*.onnx"]);
        }
        if (scenario == "clip")
        {
            var vm = new ClipGroupingDialogViewModel(service, configuration,
                new GalleryNodeViewModel("Gallery", @"C:\photos", true, Guid.NewGuid()), picker);
            return (vm.BrowseModelCommand, () => vm.ModelPath, value => vm.ModelPath = value, ["*.onnx"]);
        }
        if (scenario == "gallery")
        {
            var vm = new GalleryEditorDialogViewModel(Substitute.For<ICloseable>(), null, null, null, null, picker);
            return (vm.BrowseFolderCommand, () => vm.RootPath, value => vm.RootPath = value, null);
        }

        var settings = new SettingsDialogViewModel(configuration, pathPicker: picker);
        return scenario switch
        {
            "settings-wd" => (settings.BrowseAutoTagModelPathCommand, () => settings.AutoTagModelPath,
                value => settings.AutoTagModelPath = value, ["*.onnx"]),
            "settings-tags" => (settings.BrowseAutoTagTagsPathCommand, () => settings.AutoTagTagsPath,
                value => settings.AutoTagTagsPath = value, ["*.csv", "*.txt"]),
            "settings-yolo" => (settings.BrowseYoloTagModelPathCommand, () => settings.YoloTagModelPath,
                value => settings.YoloTagModelPath = value, ["*.onnx"]),
            "settings-clip" => (settings.BrowseClipGroupingModelPathCommand, () => settings.ClipGroupingModelPath,
                value => settings.ClipGroupingModelPath = value, ["*.onnx"]),
            "settings-ffmpeg" => (settings.BrowseLlmFFmpegPathCommand, () => settings.LlmFFmpegPath,
                value => settings.LlmFFmpegPath = value, null),
            "settings-qdrant" => (settings.BrowseLlmQdrantExePathCommand, () => settings.LlmQdrantExePath,
                value => settings.LlmQdrantExePath = value, ["*.exe"]),
            "settings-db" => (settings.BrowseXnViewDbFolderCommand, () => settings.XnViewDbFolder,
                value => settings.XnViewDbFolder = value, null),
            "settings-images" => (settings.BrowseXnViewImagesCatalogPathCommand, () => settings.XnViewImagesCatalogPath,
                value => settings.XnViewImagesCatalogPath = value, null),
            "settings-backups" => (settings.BrowseXnViewBackupsFolderCommand, () => settings.XnViewBackupsFolder,
                value => settings.XnViewBackupsFolder = value, null),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
    }
}

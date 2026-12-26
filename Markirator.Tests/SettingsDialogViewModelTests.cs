using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.ViewModels.Settings;
using Markirator.Core;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using System.Text.Json.Nodes;

namespace Markirator.Tests;

[TestFixture]
public class SettingsDialogViewModelTests
{
    private string _settingsPath = null!;

    [SetUp]
    public void SetUp() =>
        _settingsPath = Path.Combine(Path.GetTempPath(), $"markirator-settings-{Guid.NewGuid():N}.json");

    [TearDown]
    public void TearDown() => File.Delete(_settingsPath);

    [Test]
    public void MissingClipSection_LoadsDefaultModelPathAndGroupCount()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();

        // Act
        var vm = new SettingsDialogViewModel(configuration, _settingsPath);

        // Assert
        Assert.That(vm.ClipGroupingModelPath, Is.EqualTo(@"models\clip-vit-base-patch32\vision_model.onnx"));
        Assert.That(vm.ClipGroupingGroupCount, Is.EqualTo(10));
        Assert.That(vm.ClipGroupingAutomatic, Is.True);
        Assert.That(vm.ClipGroupingMinimumGroupSize, Is.EqualTo(5));
        Assert.That(vm.IsClipFixedGroupCountVisible, Is.False);
    }

    [TestCase("invalid", 10)]
    [TestCase("0", 1)]
    [TestCase("201", 200)]
    [TestCase("25", 25)]
    public void ConfiguredGroupCount_UsesSameBoundsAsGroupingDialog(string value, int expected)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ClipGrouping:GroupCount"] = value }).Build();

        // Act
        var vm = new SettingsDialogViewModel(configuration, _settingsPath);

        // Assert
        Assert.That(vm.ClipGroupingGroupCount, Is.EqualTo(expected));
    }

    [TestCase(false, false)]
    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    public async Task SavingClipSettings_PreservesUnknownKeysAndUpdatesGroupingDefaults(bool existingSection, bool automatic)
    {
        // Arrange
        var original = new JsonObject
        {
            ["OtherSection"] = new JsonObject { ["Keep"] = "untouched" }
        };
        if (existingSection)
            original["ClipGrouping"] = new JsonObject { ["FutureOption"] = "preserved" };
        await File.WriteAllTextAsync(_settingsPath, original.ToJsonString());
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddJsonFile(_settingsPath).Build();
        var vm = new SettingsDialogViewModel(configuration, _settingsPath)
        {
            ClipGroupingModelPath = @"models\custom\vision_model.onnx",
            ClipGroupingGroupCount = 24,
            ClipGroupingAutomatic = automatic,
            ClipGroupingMinimumGroupSize = 8
        };
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        await vm.SaveCommand.ExecuteAsync(null);
        var saved = JsonNode.Parse(await File.ReadAllTextAsync(_settingsPath))!;
        var reopened = new SettingsDialogViewModel(configuration, _settingsPath);
        var grouping = new ClipGroupingDialogViewModel(Substitute.For<IMarkiratorService>(), configuration,
            new GalleryNodeViewModel("Gallery", @"C:\images", true, Guid.NewGuid()));

        // Assert
        Assert.That(vm.IsConfirmed, Is.True, vm.ErrorMessage);
        Assert.That(closed, Is.True);
        Assert.That(saved["ClipGrouping"]!["ModelPath"]!.GetValue<string>(), Is.EqualTo(vm.ClipGroupingModelPath));
        Assert.That(saved["ClipGrouping"]!["GroupCount"]!.GetValue<int>(), Is.EqualTo(24));
        Assert.That(saved["ClipGrouping"]!["Automatic"]!.GetValue<bool>(), Is.EqualTo(automatic));
        Assert.That(saved["ClipGrouping"]!["MinimumGroupSize"]!.GetValue<int>(), Is.EqualTo(8));
        Assert.That(saved["OtherSection"]!["Keep"]!.GetValue<string>(), Is.EqualTo("untouched"));
        if (existingSection)
            Assert.That(saved["ClipGrouping"]!["FutureOption"]!.GetValue<string>(), Is.EqualTo("preserved"));
        Assert.That(reopened.ClipGroupingModelPath, Is.EqualTo(vm.ClipGroupingModelPath));
        Assert.That(reopened.ClipGroupingGroupCount, Is.EqualTo(24));
        Assert.That(grouping.ModelPath, Is.EqualTo(AppPaths.ResolveAppRelative(vm.ClipGroupingModelPath)));
        Assert.That(grouping.GroupCount, Is.EqualTo(24));
        Assert.That(reopened.ClipGroupingAutomatic, Is.EqualTo(automatic));
        Assert.That(reopened.ClipGroupingMinimumGroupSize, Is.EqualTo(8));
        Assert.That(grouping.Automatic, Is.EqualTo(automatic));
        Assert.That(grouping.MinimumGroupSize, Is.EqualTo(8));
    }

    [TestCase(0)]
    [TestCase(201)]
    public async Task InvalidGroupCount_DoesNotSaveOrClose(int groupCount)
    {
        // Arrange
        const string original = """{"ClipGrouping":{"GroupCount":10}}""";
        await File.WriteAllTextAsync(_settingsPath, original);
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddJsonFile(_settingsPath).Build();
        var vm = new SettingsDialogViewModel(configuration, _settingsPath)
        {
            ClipGroupingGroupCount = groupCount,
            ClipGroupingAutomatic = false
        };
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        await vm.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(closed, Is.False);
        Assert.That(vm.HasError, Is.True);
        Assert.That(await File.ReadAllTextAsync(_settingsPath), Is.EqualTo(original));
    }

    [Test]
    public async Task Cancel_DoesNotWriteChangedClipSettings()
    {
        // Arrange
        const string original = """{"ClipGrouping":{"ModelPath":"old.onnx","GroupCount":10}}""";
        await File.WriteAllTextAsync(_settingsPath, original);
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddJsonFile(_settingsPath).Build();
        var vm = new SettingsDialogViewModel(configuration, _settingsPath)
        {
            ClipGroupingModelPath = "new.onnx",
            ClipGroupingGroupCount = 30
        };
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;

        // Act
        vm.CancelCommand.Execute(null);

        // Assert
        Assert.That(closed, Is.True);
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(await File.ReadAllTextAsync(_settingsPath), Is.EqualTo(original));
    }

    [TestCase(1)]
    [TestCase(10001)]
    public async Task InvalidAutomaticMinimum_DoesNotSaveOrClose(int minimum)
    {
        // Arrange
        const string original = """{"ClipGrouping":{"GroupCount":10}}""";
        await File.WriteAllTextAsync(_settingsPath, original);
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddJsonFile(_settingsPath).Build();
        var vm = new SettingsDialogViewModel(configuration, _settingsPath)
        {
            ClipGroupingAutomatic = true,
            ClipGroupingMinimumGroupSize = minimum
        };

        // Act
        await vm.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(vm.HasError, Is.True);
        Assert.That(await File.ReadAllTextAsync(_settingsPath), Is.EqualTo(original));
    }

    [TestCase("invalid", 5)]
    [TestCase("1", 2)]
    [TestCase("10001", 10000)]
    [TestCase("7", 7)]
    public void ConfiguredMinimumSize_UsesSameBoundsAsGroupingDialog(string value, int expected)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ClipGrouping:MinimumGroupSize"] = value }).Build();

        // Act
        var vm = new SettingsDialogViewModel(configuration, _settingsPath);
        var grouping = new ClipGroupingDialogViewModel(Substitute.For<IMarkiratorService>(), configuration,
            new GalleryNodeViewModel("Gallery", @"C:\images", true, Guid.NewGuid()));

        // Assert
        Assert.That(vm.ClipGroupingMinimumGroupSize, Is.EqualTo(expected));
        Assert.That(grouping.MinimumGroupSize, Is.EqualTo(expected));
    }

    [TestCase("invalid", 6)]
    [TestCase("-1", 0)]
    [TestCase("0", 0)]
    [TestCase("65", 64)]
    [TestCase("8", 8)]
    public void ConfiguredHashDistance_UsesSameBoundsInSettingsAndGrouping(string value, int expected)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["PerceptualGrouping:MaxDistance"] = value }).Build();

        // Act
        var settings = new SettingsDialogViewModel(configuration, _settingsPath);
        var grouping = new PerceptualGroupingDialogViewModel(Substitute.For<IMarkiratorService>(), configuration,
            new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid()));

        // Assert
        Assert.That(settings.PerceptualGroupingMaxDistance, Is.EqualTo(expected));
        Assert.That(grouping.MaxDistance, Is.EqualTo(expected));
    }

    [Test]
    public async Task SavingHashDistance_PreservesOtherKeysAndReloadsGroupingDefaults()
    {
        // Arrange
        await File.WriteAllTextAsync(_settingsPath,
            """{"PerceptualGrouping":{"FutureOption":"keep"},"Other":{"Keep":42}}""");
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddJsonFile(_settingsPath).Build();
        var vm = new SettingsDialogViewModel(configuration, _settingsPath) { PerceptualGroupingMaxDistance = 8 };

        // Act
        await vm.SaveCommand.ExecuteAsync(null);
        var json = JsonNode.Parse(await File.ReadAllTextAsync(_settingsPath))!;
        var grouping = new PerceptualGroupingDialogViewModel(Substitute.For<IMarkiratorService>(), configuration,
            new GalleryNodeViewModel("Images", @"C:\images", true, Guid.NewGuid()));

        // Assert
        Assert.That(vm.IsConfirmed, Is.True, vm.ErrorMessage);
        Assert.That(json["PerceptualGrouping"]!["MaxDistance"]!.GetValue<int>(), Is.EqualTo(8));
        Assert.That(json["PerceptualGrouping"]!["FutureOption"]!.GetValue<string>(), Is.EqualTo("keep"));
        Assert.That(json["Other"]!["Keep"]!.GetValue<int>(), Is.EqualTo(42));
        Assert.That(grouping.MaxDistance, Is.EqualTo(8));
    }

    [TestCase(-1)]
    [TestCase(65)]
    public async Task InvalidHashDistance_DoesNotSaveSettings(int distance)
    {
        // Arrange
        const string original = """{"PerceptualGrouping":{"MaxDistance":6}}""";
        await File.WriteAllTextAsync(_settingsPath, original);
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddJsonFile(_settingsPath).Build();
        var vm = new SettingsDialogViewModel(configuration, _settingsPath) { PerceptualGroupingMaxDistance = distance };

        // Act
        await vm.SaveCommand.ExecuteAsync(null);

        // Assert
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(vm.HasError, Is.True);
        Assert.That(await File.ReadAllTextAsync(_settingsPath), Is.EqualTo(original));
    }
}

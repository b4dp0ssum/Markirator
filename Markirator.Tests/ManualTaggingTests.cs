using Avalonia.Input;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Tagging;
using Microsoft.Extensions.Configuration;
using System.Text.Json.Nodes;
using FileInfo = Markirator.Core.GalleryManagement.Model.FileInfo;

namespace Markirator.Tests;

[TestFixture]
public class ManualTaggingTests
{
    [TestCase("Ctrl+1", true)]
    [TestCase("Ctrl+0", true)]
    [TestCase("Ctrl+Shift+T", true)]
    [TestCase("Alt+R", true)]
    [TestCase("F8", true)]
    [TestCase("A", false)]
    [TestCase("Shift+A", false)]
    [TestCase("Left", false)]
    [TestCase("", false)]
    [TestCase("Ctrl+NotAKey", false)]
    public void GesturesAreValidated(string text, bool expected)
    {
        Assert.That(TaggingHotkey.TryParse(text, out _), Is.EqualTo(expected));
    }

    [Test]
    public void PresetsContainOnlyRatingsOneThroughFive()
    {
        Assert.That(TaggingHotkey.Presets.Select(h => h.Value), Is.EqualTo(new[] { "1", "2", "3", "4", "5" }));
        Assert.That(TaggingHotkey.Presets.All(h => h.Name == "UserRate"), Is.True);
        foreach (var preset in TaggingHotkey.Presets)
        {
            Assert.That(TaggingHotkey.TryParse(preset.Gesture, out var gesture), Is.True);
            Assert.That(gesture!.Key, Is.EqualTo(Key.D1 + int.Parse(preset.Value) - 1));
            Assert.That(gesture.KeyModifiers, Is.EqualTo(KeyModifiers.Control));
        }
    }

    [TestCase("Ctrl+1")]
    [TestCase("Ctrl+2")]
    [TestCase("Ctrl+3")]
    [TestCase("Ctrl+4")]
    [TestCase("Ctrl+5")]
    public void BuiltInShortcutsCannotBeReassigned(string gesture)
    {
        var vm = CreateDialog();
        vm.Hotkeys.Add(Row(gesture));
        Assert.That(vm.Validate(), Is.Null);
        Assert.That(vm.ErrorMessage, Does.Contain("reserved"));
    }

    [Test]
    public void DuplicateGesturesAreRejectedRegardlessOfSpelling()
    {
        var vm = CreateDialog();
        vm.Hotkeys.Add(Row("Ctrl+Shift+T"));
        vm.Hotkeys.Add(Row("Shift+Ctrl+T"));
        Assert.That(vm.Validate(), Is.Null);
        Assert.That(vm.ErrorMessage, Does.Contain("duplicated"));
    }

    [TestCase("", "yes")]
    [TestCase("Rating", " ")]
    public void NameAndValueAreRequired(string name, string value)
    {
        var vm = CreateDialog();
        vm.Hotkeys.Add(new TaggingHotkeyRowViewModel { Gesture = "Ctrl+0", Name = name, Value = value });
        Assert.That(vm.Validate(), Is.Null);
    }

    [Test]
    public async Task SettingsRoundTripPreservesOtherSectionsAndAllowsRemovingAllShortcuts()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"hotkeys-{Guid.NewGuid():N}.json");
        try
        {
            await File.WriteAllTextAsync(path, """{"Llm":{"Model":"keep"},"ManualTagging":{"Other":"keep"}}""");
            using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddJsonFile(path).Build();
            var vm = new TaggingHotkeysDialogViewModel(configuration, path);
            vm.Hotkeys.Add(Row("Ctrl+0"));
            await vm.SaveCommand.ExecuteAsync(null);

            Assert.That(vm.IsConfirmed, Is.True, vm.ErrorMessage);
            var loaded = TaggingHotkey.Load(configuration);
            Assert.That(loaded, Has.Length.EqualTo(1));
            Assert.That(loaded[0].Name, Is.EqualTo("Favorite"));
            Assert.That(KeyGesture.Parse(loaded[0].Gesture).Key, Is.EqualTo(Key.D0));
            var json = JsonNode.Parse(await File.ReadAllTextAsync(path))!;
            Assert.That(json["Llm"]!["Model"]!.GetValue<string>(), Is.EqualTo("keep"));
            Assert.That(json["ManualTagging"]!["Other"]!.GetValue<string>(), Is.EqualTo("keep"));

            var second = new TaggingHotkeysDialogViewModel(configuration, path);
            second.Hotkeys.Clear();
            await second.SaveCommand.ExecuteAsync(null);
            Assert.That(TaggingHotkey.Load(configuration), Is.Empty);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task SaveErrorDoesNotConfirmOrCloseDialog()
    {
        var vm = new TaggingHotkeysDialogViewModel(new ConfigurationBuilder().Build(),
            Path.Combine(TestContext.CurrentContext.WorkDirectory, Guid.NewGuid().ToString(), "missing.json"));
        var closed = false;
        vm.RequestClose += (_, _) => closed = true;
        await vm.SaveCommand.ExecuteAsync(null);
        Assert.That(vm.IsConfirmed, Is.False);
        Assert.That(closed, Is.False);
        Assert.That(vm.ErrorMessage, Does.Contain("Failed to save"));
    }

    [Test]
    public void NavigationUsesDisplayedOrderAndSkipsOtherDirectoriesAndNonImages()
    {
        var current = Image(@"C:\photos\z.jpg");
        var otherFolder = Image(@"C:\other\a.jpg");
        var video = Image(@"C:\photos\a.mp4");
        var unindexed = Image(@"C:\photos\b.jpg", false);
        var next = Image(@"C:\photos\c.PNG");
        var earlierAlphabetically = Image(@"C:\photos\a.jpg");
        FileInfoViewModel[] displayed = [current, otherFolder, video, unindexed, next, earlierAlphabetically];

        Assert.That(ManualTaggingNavigation.FindNext(displayed, current), Is.SameAs(next));
        Assert.That(ManualTaggingNavigation.FindNext(displayed, earlierAlphabetically), Is.Null);
    }

    private static TaggingHotkeysDialogViewModel CreateDialog() => new(new ConfigurationBuilder().Build());
    private static TaggingHotkeyRowViewModel Row(string gesture) =>
        new() { Gesture = gesture, Name = "Favorite", Value = "yes" };
    private static FileInfoViewModel Image(string path, bool indexed = true) =>
        new(new FileInfo { Id = indexed ? Guid.NewGuid() : Guid.Empty, FilePath = path });
}

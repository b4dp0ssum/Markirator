using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.ViewModels.Settings;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using Markirator.Core;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class DialogProcessingStateTests
{
    [AvaloniaTest]
    [TestCase("WD14")]
    [TestCase("YOLO")]
    [TestCase("XnView")]
    [TestCase("XnView import")]
    [TestCase("CLIP")]
    [TestCase("pHash")]
    [TestCase("LLM")]
    [TestCase("LLM reindex")]
    public void Processing_DisablesInputsAndActionsExceptStopAndRestoresAvailability(string scenario)
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var (dialog, setBusy) = CreateProcessingDialog(scenario, configuration);
        var window = ShowDialog(dialog);
        try
        {
            var actions = (ProcessingDialogActions)dialog.HeaderActions!;
            var stop = actions.FindControl<Button>("StopButton")!;
            var inputs = dialog.GetLogicalDescendants()
                .Concat(actions.GetLogicalDescendants())
                .OfType<Control>()
                .Where(control => control is TextBox or ComboBox or Slider or NumericUpDown or CheckBox or Button)
                .Where(control => control != stop)
                .ToArray();
            var originalAvailability = inputs.Select(control => control.IsEffectivelyEnabled).ToArray();

            // Act
            setBusy(true);
            Dispatcher.UIThread.RunJobs();

            // Assert
            Assert.That(inputs, Is.Not.Empty);
            Assert.That(inputs.Where(control => control.IsEffectivelyEnabled), Is.Empty);
            Assert.That(stop.IsEffectivelyEnabled, Is.True);
            Assert.That(actions.ShowStop, Is.True);
            Assert.That(dialog.CanDismiss, Is.False);

            // Act
            setBusy(false);
            Dispatcher.UIThread.RunJobs();

            // Assert
            Assert.That(inputs.Select(control => control.IsEffectivelyEnabled), Is.EqualTo(originalAvailability));
            Assert.That(actions.ShowStop, Is.False);
            Assert.That(dialog.CanDismiss, Is.True);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void RestoreProcessing_DisablesScopeMatchesAndFindButKeepsCancelAvailable()
    {
        // Arrange
        var dialog = new RestoreDialog(
            Substitute.For<IMarkiratorService>(),
            new Targets(null, null, null),
            [new RestoreScope()]);
        var vm = (RestoreDialogViewModel)dialog.DataContext!;
        var window = ShowDialog(dialog);
        try
        {
            var scope = dialog.GetLogicalDescendants().OfType<ComboBox>().Single();
            var matches = dialog.GetLogicalDescendants().OfType<DataGrid>().Single();
            var find = dialog.GetLogicalDescendants().OfType<IconButton>().Single(button => button.Label == "FIND");
            var actions = (DialogActions)dialog.HeaderActions!;
            var cancel = actions.FindControl<Button>("CloseButton")!;

            // Act
            vm.IsBusy = true;

            // Assert
            Assert.That(scope.IsEffectivelyEnabled, Is.False);
            Assert.That(matches.IsEffectivelyEnabled, Is.False);
            Assert.That(((Button)find.Content!).IsEffectivelyEnabled, Is.False);
            Assert.That(cancel.IsEffectivelyEnabled, Is.True);

            // Act
            vm.IsBusy = false;

            // Assert
            Assert.That(scope.IsEffectivelyEnabled, Is.True);
            Assert.That(matches.IsEffectivelyEnabled, Is.True);
            Assert.That(((Button)find.Content!).IsEffectivelyEnabled, Is.True);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public void SavingHotkeys_DisablesTableAndAddButKeepsCancelAvailable()
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var vm = new TaggingHotkeysDialogViewModel(configuration);
        var dialog = new TaggingHotkeysDialog(vm);
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var window = new Window { Content = host, Width = 1000, Height = 600 };
        window.Styles.Add(new FluentTheme());
        window.Show();
        _ = state.ShowAsync(dialog);
        window.UpdateLayout();
        try
        {
            var table = dialog.GetLogicalDescendants().OfType<DataGrid>().Single();
            var actions = (DialogActions)dialog.HeaderActions!;
            var add = (Button)dialog.HeaderContent!;
            var save = actions.FindControl<Button>("PrimaryButton")!;
            var cancel = actions.FindControl<Button>("CloseButton")!;

            // Act
            vm.IsSaving = true;

            // Assert
            Assert.That(table.IsEffectivelyEnabled, Is.False);
            Assert.That(add.IsEffectivelyEnabled, Is.False);
            Assert.That(save.IsEffectivelyEnabled, Is.False);
            Assert.That(cancel.IsEffectivelyEnabled, Is.True);

            // Act
            vm.IsSaving = false;

            // Assert
            Assert.That(table.IsEffectivelyEnabled, Is.True);
            Assert.That(add.IsEffectivelyEnabled, Is.True);
            Assert.That(save.IsEffectivelyEnabled, Is.True);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    public async Task SavingSettings_DisablesAllTabsButKeepsCancelAvailableAndRestoresAfterFailure()
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var settingsPath = Path.Combine(Path.GetTempPath(), $"markirator-dialog-{Guid.NewGuid():N}.json");
        await File.WriteAllTextAsync(settingsPath, "{invalid json");
        var vm = new SettingsDialogViewModel(configuration, settingsPath);
        var dialog = new SettingsDialog(vm);
        var window = ShowDialog(dialog);
        try
        {
            var tabs = dialog.GetLogicalDescendants().OfType<TabControl>().Single();
            var actions = (DialogActions)dialog.HeaderActions!;
            var cancel = actions.FindControl<Button>("CloseButton")!;
            bool? enabledWhileSaving = null;
            bool? cancelEnabledWhileSaving = null;
            vm.SaveCommand.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(vm.SaveCommand.IsRunning) && vm.SaveCommand.IsRunning)
                {
                    enabledWhileSaving = tabs.IsEffectivelyEnabled;
                    cancelEnabledWhileSaving = cancel.IsEffectivelyEnabled;
                }
            };

            // Act
            await vm.SaveCommand.ExecuteAsync(null);

            // Assert
            Assert.That(enabledWhileSaving, Is.False);
            Assert.That(cancelEnabledWhileSaving, Is.True);
            Assert.That(tabs.IsEffectivelyEnabled, Is.True);
            Assert.That(vm.HasError, Is.True);
        }
        finally
        {
            window.Close();
            File.Delete(settingsPath);
        }
    }

    [AvaloniaTest]
    public void QdrantStarting_DisablesParametersAndOtherOperationsUntilFinished()
    {
        // Arrange
        using var configuration = CreateConfiguration();
        var vm = new LlmDescribeDialogViewModel(Substitute.For<IMarkiratorService>(), configuration);
        var dialog = new LlmDescribeDialog(vm);
        var window = ShowDialog(dialog);
        try
        {
            var rewrite = dialog.GetLogicalDescendants().OfType<CheckBox>().Single();

            // Act
            vm.IsQdrantStarting = true;

            // Assert
            Assert.That(rewrite.IsEffectivelyEnabled, Is.False);
            Assert.That(vm.StartCommand.CanExecute(null), Is.False);
            Assert.That(vm.ReindexCommand.CanExecute(null), Is.False);
            Assert.That(vm.StartQdrantCommand.CanExecute(null), Is.False);

            // Act
            vm.IsQdrantStarting = false;

            // Assert
            Assert.That(rewrite.IsEffectivelyEnabled, Is.True);
            Assert.That(vm.StartCommand.CanExecute(null), Is.True);
            Assert.That(vm.StartQdrantCommand.CanExecute(null), Is.True);
        }
        finally
        {
            window.Close();
        }
    }

    private static ConfigurationRoot CreateConfiguration()
    {
        return (ConfigurationRoot)new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AutoTag:ModelPath"] = "model.onnx",
                ["AutoTag:TagsPath"] = "tags.csv",
                ["YoloTag:ModelPath"] = "model.onnx",
                ["Llm:DescriptionModelName"] = "model"
            })
            .Build();
    }

    private static (OverlayDialog Dialog, Action<bool> SetBusy) CreateProcessingDialog(
        string scenario,
        IConfiguration configuration)
    {
        var service = Substitute.For<IMarkiratorService>();
        var node = new GalleryNodeViewModel("Gallery", @"C:\photos", true, Guid.NewGuid());

        switch (scenario)
        {
            case "WD14":
                var wd = new AutoTagDialogViewModel(service, configuration);
                return (new AutoTagDialog(wd), busy => wd.IsRunning = busy);
            case "YOLO":
                var yolo = new YoloTagDialogViewModel(service, configuration);
                return (new YoloTagDialog(yolo), busy => yolo.IsRunning = busy);
            case "XnView":
                var xn = new ImportToXnViewDialogViewModel(service, configuration, new Targets(null, null, null), "Files");
                return (new ImportToXnViewDialog(xn), busy => xn.IsRunning = busy);
            case "XnView import":
                var import = new ImportFromXnViewDialogViewModel(service, configuration, new Targets(null, null, null), "Files");
                return (new ImportFromXnViewDialog(import), busy => import.IsRunning = busy);
            case "CLIP":
                var clip = new ClipGroupingDialogViewModel(service, configuration, node);
                return (new ClipGroupingDialog(clip), busy => clip.IsRunning = busy);
            case "pHash":
                var hash = new PerceptualGroupingDialogViewModel(service, configuration, node);
                return (new PerceptualGroupingDialog(hash), busy => hash.IsRunning = busy);
            case "LLM":
            case "LLM reindex":
                var llm = new LlmDescribeDialogViewModel(service, configuration);
                return (new LlmDescribeDialog(llm), busy =>
                {
                    if (scenario == "LLM")
                        llm.IsRunning = busy;
                    else
                        llm.IsReindexing = busy;
                });
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario));
        }
    }

    private static Window ShowDialog(OverlayDialog dialog)
    {
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var window = new Window { Content = host, Width = 1000, Height = 800 };
        window.Styles.Add(new FluentTheme());
        window.Show();
        _ = state.ShowAsync(dialog);
        window.UpdateLayout();
        return window;
    }
}

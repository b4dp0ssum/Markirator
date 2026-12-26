using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using CommunityToolkit.Mvvm.Input;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.ImageGrouping;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using Markirator.Core.UseCases.Complex.FindRestoreMatches;
using Markirator.Core.UseCases.Tools.Targets;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class DialogComponentsTests
{
    [Test]
    public void AddAttributesTable_UsesInlineEditorsForNameAndValue()
    {
        // Arrange
        var vm = new AddAttributesDialogViewModel(1);
        var dialog = new AddAttributesDialog(vm);
        var table = dialog.GetLogicalDescendants().OfType<DataGrid>().Single();

        // Act
        var inputs = table.Columns
            .OfType<DataGridTemplateColumn>()
            .Select(column => column.CellTemplate!.Build(vm.Attributes[0]))
            .OfType<TextBox>()
            .ToArray();

        // Assert
        Assert.That(inputs, Has.Length.EqualTo(2));
        Assert.That(inputs.Select(input => input.Watermark), Is.EqualTo(new[] { "Name", "Value" }));
        foreach (var input in inputs)
        {
            Assert.That(input.IsReadOnly, Is.False);
            Assert.That(input.AcceptsReturn, Is.False);
        }
    }

    [Test]
    public void DialogActions_ForwardCommandsAndRetainCallerDataContext()
    {
        // Arrange
        var context = new object();
        var primaryCount = 0;
        var closeCount = 0;
        var primary = new RelayCommand(() => primaryCount++);
        var close = new RelayCommand(() => closeCount++);
        var leading = new TextBlock { Text = "Additional content" };
        var actions = new DialogActions
        {
            DataContext = context,
            LeadingContent = leading,
            PrimaryCommand = primary,
            CloseCommand = close
        };
        var primaryButton = actions.FindControl<Button>("PrimaryButton")!;
        var closeButton = actions.FindControl<Button>("CloseButton")!;

        // Act
        primaryButton.Command!.Execute(null);
        closeButton.Command!.Execute(null);

        // Assert
        Assert.That(primaryCount, Is.EqualTo(1));
        Assert.That(closeCount, Is.EqualTo(1));
        Assert.That(actions.DataContext, Is.SameAs(context));
        Assert.That(primaryButton.IsVisible, Is.True);
        Assert.That(AutomationProperties.GetName(primaryButton), Is.EqualTo("SAVE"));
        Assert.That(AutomationProperties.GetName(closeButton), Is.EqualTo("CANCEL"));
        Assert.That(ToolTip.GetTip(primaryButton), Is.EqualTo("SAVE"));
        Assert.That(ToolTip.GetTip(closeButton), Is.EqualTo("CANCEL"));
        Assert.That(((TextBlock)primaryButton.Content!).Text, Is.EqualTo(""));
        Assert.That(((TextBlock)closeButton.Content!).Text, Is.EqualTo(""));
        Assert.That(primaryButton.Classes, Does.Contain("icon-action"));
        Assert.That(closeButton.Classes, Does.Contain("icon-action"));
        Assert.That(actions.LeadingContent, Is.SameAs(leading));

        // Act
        actions.CanClose = false;
        actions.PrimaryCommand = null;
        actions.CloseLabel = "CLOSE";

        // Assert
        Assert.That(closeButton.IsEnabled, Is.False);
        Assert.That(primaryButton.IsVisible, Is.False);
        Assert.That(AutomationProperties.GetName(closeButton), Is.EqualTo("CLOSE"));
    }

    [Test]
    public void PrimaryCommandAvailability_IsPreservedByHeaderButton()
    {
        // Arrange
        var allowed = false;
        var command = new RelayCommand(() => { }, () => allowed);
        var actions = new DialogActions { PrimaryCommand = command };
        var button = actions.FindControl<Button>("PrimaryButton")!;

        // Act
        var initiallyAllowed = button.Command!.CanExecute(null);
        allowed = true;
        command.NotifyCanExecuteChanged();

        // Assert
        Assert.That(initiallyAllowed, Is.False);
        Assert.That(button.Command.CanExecute(null), Is.True);
    }

    [Test]
    public void ProcessingActions_StopAndProgressHaveIndependentVisibility()
    {
        // Arrange
        var stopCount = 0;
        var actions = new ProcessingDialogActions
        {
            ShowStop = true,
            ShowProgress = false,
            CanClose = false,
            Progress = 42,
            PrimaryLabel = "GROUP",
            StopCommand = new RelayCommand(() => stopCount++)
        };
        var inner = actions.GetLogicalDescendants().OfType<DialogActions>().Single();
        var leading = (Grid)inner.LeadingContent!;
        var progress = leading.Children.OfType<ProgressBar>().Single();
        var stop = leading.Children.OfType<Button>().Single();

        // Act
        stop.Command!.Execute(null);

        // Assert
        Assert.That(stopCount, Is.EqualTo(1));
        Assert.That(stop.IsVisible, Is.True);
        Assert.That(((TextBlock)stop.Content!).Text, Is.EqualTo(""));
        Assert.That(stop.Classes, Does.Contain("icon-action"));
        Assert.That(ToolTip.GetTip(stop), Is.EqualTo("STOP"));
        Assert.That(progress.IsVisible, Is.False);
        Assert.That(progress.Value, Is.EqualTo(42));
        Assert.That(inner.CanClose, Is.False);
        Assert.That(inner.PrimaryLabel, Is.EqualTo("GROUP"));

        // Act
        actions.ShowProgress = true;
        actions.ShowStop = false;
        actions.Progress = 73;

        // Assert
        Assert.That(progress.IsVisible, Is.True);
        Assert.That(progress.Value, Is.EqualTo(73));
        Assert.That(stop.IsVisible, Is.False);
    }

    [Test]
    public void ProcessingHeader_ReplacingViewModelUpdatesCommandsAndBusyState()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var service = Substitute.For<Core.IMarkiratorService>();
        var old = new LlmDescribeDialogViewModel(service, configuration) { IsRunning = true };
        var dialog = new LlmDescribeDialog(old);
        var actions = (ProcessingDialogActions)dialog.HeaderActions!;
        var next = new LlmDescribeDialogViewModel(service, configuration);

        // Act
        dialog.DataContext = next;

        // Assert
        Assert.That(actions.DataContext, Is.SameAs(next));
        Assert.That(actions.PrimaryCommand, Is.SameAs(next.StartCommand));
        Assert.That(actions.CloseCommand, Is.SameAs(next.CloseCommand));
        Assert.That(actions.StopCommand, Is.SameAs(next.CancelCommand));
        Assert.That(actions.CanClose, Is.True);
        Assert.That(actions.ShowStop, Is.False);
        Assert.That(actions.ShowProgress, Is.False);

        // Act
        next.IsReindexing = true;
        old.IsRunning = false;

        // Assert
        Assert.That(actions.CanClose, Is.False);
        Assert.That(actions.ShowStop, Is.True);
        Assert.That(actions.ShowProgress, Is.False);
    }

    [Test]
    public void LlmReindexing_ShowsStopWithoutDescriptionProgress()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var vm = new LlmDescribeDialogViewModel(Substitute.For<Core.IMarkiratorService>(), configuration);
        var dialog = new LlmDescribeDialog(vm);
        var actions = (ProcessingDialogActions)dialog.HeaderActions!;

        // Act
        vm.IsReindexing = true;

        // Assert
        Assert.That(actions.ShowStop, Is.True);
        Assert.That(actions.ShowProgress, Is.False);
        Assert.That(actions.CanClose, Is.False);
        Assert.That(actions.StopCommand, Is.SameAs(vm.CancelCommand));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void GroupingDialog_ClosingRestrictionUsesCurrentViewModel(bool clip)
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var service = Substitute.For<Core.IMarkiratorService>();
        var node = new GalleryNodeViewModel("Gallery", @"C:\photos", true, Guid.NewGuid());
        var oldClip = new ClipGroupingDialogViewModel(service, configuration, node) { IsRunning = true };
        var oldHash = new PerceptualGroupingDialogViewModel(service, configuration, node) { IsRunning = true };
        OverlayDialog dialog = clip ? new ClipGroupingDialog(oldClip) : new PerceptualGroupingDialog(oldHash);
        var closed = false;
        dialog.Closed += (_, _) => closed = true;

        // Act
        dialog.Close();

        // Assert
        Assert.That(closed, Is.False);

        // Act
        if (clip)
        {
            var next = new ClipGroupingDialogViewModel(service, configuration, node);
            dialog.DataContext = next;
            next.CloseCommand.Execute(null);
        }
        else
        {
            var next = new PerceptualGroupingDialogViewModel(service, configuration, node);
            dialog.DataContext = next;
            next.CloseCommand.Execute(null);
        }

        // Assert
        Assert.That(closed, Is.True);
    }

    [Test]
    public void HotkeysDialog_DoesNotCloseWhileSavingAndUsesCurrentViewModel()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var old = new TaggingHotkeysDialogViewModel(configuration) { IsSaving = true };
        var dialog = new TaggingHotkeysDialog(old);
        var closed = false;
        dialog.Closed += (_, _) => closed = true;

        // Act
        dialog.Close();

        // Assert
        Assert.That(closed, Is.False);

        // Act
        var next = new TaggingHotkeysDialogViewModel(configuration);
        dialog.DataContext = next;
        next.CancelCommand.Execute(null);

        // Assert
        Assert.That(closed, Is.True);
    }

    [Test]
    public async Task RestoreDismissal_StopsBusyOperationBeforeAllowingClosure()
    {
        // Arrange
        var service = Substitute.For<Core.IMarkiratorService>();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var completion = new TaskCompletionSource<FindRestoreMatches_Result>(TaskCreationOptions.RunContinuationsAsynchronously);
        var operationToken = CancellationToken.None;
        service.FindRestoreMatches(Arg.Any<FindRestoreMatches_Params>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                operationToken = call.Arg<CancellationToken>();
                entered.SetResult();
                return completion.Task;
            });
        var state = new DialogOverlayViewModel();
        var dialog = new RestoreDialog(service, new Targets(null, null, null), [new RestoreScope()]);
        var vm = (RestoreDialogViewModel)dialog.DataContext!;
        var shown = state.ShowAsync(dialog);
        var find = vm.FindCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Act
        state.DismissCommand.Execute(null);

        // Assert
        Assert.That(operationToken.IsCancellationRequested, Is.True);
        Assert.That(shown.IsCompleted, Is.False);
        Assert.That(vm.IsBusy, Is.True);

        // Act
        completion.SetCanceled(operationToken);
        await find;
        state.DismissCommand.Execute(null);
        await shown;

        // Assert
        Assert.That(vm.IsBusy, Is.False);
        Assert.That(state.IsOpen, Is.False);
    }

    [Test]
    public void ApplicationDialogs_UseOneSharedHeaderActionPanelAndNoBottomActions()
    {
        // Arrange
        var types = typeof(OverlayDialog).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(OverlayDialog))).ToArray();

        // Act
        var dialogs = types.Select(type =>
        {
            var dialog = (OverlayDialog)Activator.CreateInstance(type)!;
            return dialog;
        }).ToArray();

        // Assert
        Assert.That(types, Has.Length.EqualTo(19));
        foreach (var dialog in dialogs)
        {
            Assert.That(dialog.HeaderActions, Is.TypeOf<DialogActions>().Or.TypeOf<ProcessingDialogActions>(),
                dialog.GetType().Name);
            Assert.That(dialog.GetLogicalDescendants().OfType<DialogActions>(), Is.Empty,
                $"{dialog.GetType().Name}: action buttons must not remain in the body.");
        }
    }
}

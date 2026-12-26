using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Markirator.App.ViewModels.Dialogs;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.ViewModels.Tagging;
using Markirator.App.Views;
using Markirator.App.Views.Controls;
using Markirator.Core;
using Markirator.Core.GalleryManagement.Model;
using Microsoft.Extensions.Configuration;
using NSubstitute;

namespace Markirator.Tests;

[TestFixture]
public class DialogOverlayTests
{
    [AvaloniaTest]
    [TestCase(null)]
    [TestCase("")]
    public void TitleSuffix_FollowsActiveDialogAndCollapsesWhenEmpty(string? emptySuffix)
    {
        // Arrange
        var dialog = new OverlayDialog { Title = "Main title", TitleSuffix = emptySuffix };
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var window = new Window { Content = host, Width = 800, Height = 600 };
        window.Styles.Add(new FluentTheme());

        try
        {
            // Act
            window.Show();
            _ = state.ShowAsync(dialog);
            window.UpdateLayout();
            var title = host.FindControl<TextBlock>("HeaderTitle")!;
            var suffix = host.FindControl<TextBlock>("HeaderTitleSuffix")!;

            // Assert
            Assert.That(title.Text, Is.EqualTo("MAIN TITLE"));
            Assert.That(dialog.Title, Is.EqualTo("Main title"));
            Assert.That(title.Classes, Does.Contain("panel-title"));
            Assert.That(suffix.IsVisible, Is.False);

            // Act
            dialog.TitleSuffix = "Additional context";
            window.UpdateLayout();

            // Assert
            Assert.That(title.Text, Is.EqualTo("MAIN TITLE"));
            Assert.That(suffix.Text, Is.EqualTo("Additional context"));
            Assert.That(suffix.IsEffectivelyVisible, Is.True);

            // Act
            var nested = new OverlayDialog { Title = "Nested title" };
            _ = state.ShowAsync(nested);
            window.UpdateLayout();

            // Assert
            Assert.That(title.Text, Is.EqualTo("NESTED TITLE"));
            Assert.That(suffix.IsVisible, Is.False);

            // Act
            nested.Close();
            window.UpdateLayout();

            // Assert
            Assert.That(title.Text, Is.EqualTo("MAIN TITLE"));
            Assert.That(suffix.Text, Is.EqualTo("Additional context"));
            Assert.That(suffix.IsEffectivelyVisible, Is.True);

            // Act
            dialog.TitleSuffix = emptySuffix;
            window.UpdateLayout();

            // Assert
            Assert.That(suffix.IsVisible, Is.False);

            // Act
            dialog.Title = "Updated title";
            window.UpdateLayout();

            // Assert
            Assert.That(title.Text, Is.EqualTo("UPDATED TITLE"));
            Assert.That(dialog.Title, Is.EqualTo("Updated title"));
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [AvaloniaTest]
    [TestCase(true, false, false)]
    [TestCase(true, true, false)]
    [TestCase(true, false, true)]
    [TestCase(true, true, true)]
    [TestCase(false, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    [TestCase(false, true, true)]
    public void HeaderActions_SeparatorAppearsOnlyBetweenActionsAndSecondaryControls(
        bool hasActions,
        bool hasAdditionalActions,
        bool hasHelp)
    {
        // Arrange
        var dialog = new OverlayDialog
        {
            HeaderActions = hasActions ? new DialogActions() : null,
            HeaderContent = hasAdditionalActions ? new Button { Content = "+" } : null,
            HelpText = hasHelp ? "Instructions" : null
        };
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var window = new Window { Content = host, Width = 800, Height = 600 };
        window.Styles.Add(new FluentTheme());

        try
        {
            // Act
            window.Show();
            _ = state.ShowAsync(dialog);
            window.UpdateLayout();
            var actions = host.FindControl<ContentControl>("HeaderActions")!;
            var separator = host.FindControl<Border>("HeaderSeparator")!;
            var secondary = host.FindControl<StackPanel>("SecondaryHeaderActions")!;
            var help = host.FindControl<Button>("HelpButton")!;

            // Assert
            Assert.That(actions.Content, Is.SameAs(dialog.HeaderActions));
            Assert.That(separator.IsVisible, Is.EqualTo(hasActions && (hasAdditionalActions || hasHelp)));
            Assert.That(secondary.IsVisible, Is.EqualTo(hasAdditionalActions || hasHelp));
            Assert.That(help.IsVisible, Is.EqualTo(hasHelp));
            Assert.That(Grid.GetColumn(actions), Is.LessThan(Grid.GetColumn(separator)));
            Assert.That(Grid.GetColumn(separator), Is.LessThan(Grid.GetColumn(secondary)));

            // Act
            dialog.HeaderContent = null;
            dialog.HelpText = null;
            window.UpdateLayout();

            // Assert
            Assert.That(separator.IsVisible, Is.False);
            Assert.That(secondary.IsVisible, Is.False);
        }
        finally
        {
            dialog.Close();
            window.Close();
        }
    }

    [Test]
    public void DialogCard_DrawsSeparateOutlineAboveContentWithMatchingGeometry()
    {
        // Arrange
        var host = new DialogOverlayHost();
        var card = host.FindControl<Border>("DialogCard")!;
        var frame = host.FindControl<Border>("DialogFrame")!;
        var layers = (Grid)card.Child!;
        var content = (Grid)layers.Children[0];

        // Act
        card.CornerRadius = new CornerRadius(4);
        frame.BorderThickness = new Thickness(1);

        // Assert
        Assert.That(layers.Children.Last(), Is.SameAs(frame));
        Assert.That(frame.Child, Is.Null);
        Assert.That(frame.Background, Is.Null);
        Assert.That(frame.Classes, Does.Contain("dialog-frame"));
        Assert.That(frame.BorderThickness, Is.EqualTo(new Thickness(1)));
        Assert.That(frame.CornerRadius, Is.EqualTo(new CornerRadius(4)));
        Assert.That(card.BorderThickness, Is.EqualTo(new Thickness(0)));
        Assert.That(content.Margin, Is.EqualTo(frame.BorderThickness));

        // Act
        card.CornerRadius = new CornerRadius(6);
        frame.BorderThickness = new Thickness(2);

        // Assert
        Assert.That(frame.CornerRadius, Is.EqualTo(card.CornerRadius));
        Assert.That(content.Margin, Is.EqualTo(frame.BorderThickness));
    }

    [Test]
    public void ChangeDataContext_DisconnectsOldCloseSourceAndConnectsNewSource()
    {
        // Arrange
        var oldSource = new CloseSource();
        var nextSource = new CloseSource();
        var dialog = new OverlayDialog { DataContext = oldSource };
        var closed = 0;
        dialog.Closed += (_, _) => closed++;

        // Act
        dialog.DataContext = nextSource;
        oldSource.Request();

        // Assert
        Assert.That(oldSource.SubscriberCount, Is.Zero);
        Assert.That(nextSource.SubscriberCount, Is.EqualTo(1));
        Assert.That(closed, Is.Zero);

        // Act
        nextSource.Request();
        nextSource.Request();

        // Assert
        Assert.That(closed, Is.EqualTo(1));
        Assert.That(nextSource.SubscriberCount, Is.Zero);
    }

    [Test]
    public void CancelledClose_KeepsCloseSourceSubscribedUntilClosureIsAllowed()
    {
        // Arrange
        var source = new CloseSource();
        var dialog = new OverlayDialog { DataContext = source, CanDismiss = false };
        var busy = true;
        var closed = false;
        dialog.Closing += (_, e) => e.Cancel = busy;
        dialog.Closed += (_, _) => closed = true;

        // Act
        source.Request();

        // Assert
        Assert.That(closed, Is.False);
        Assert.That(source.SubscriberCount, Is.EqualTo(1));

        // Act
        busy = false;
        source.Request();

        // Assert
        Assert.That(closed, Is.True, "Programmatic completion is not blocked by CanDismiss.");
        Assert.That(source.SubscriberCount, Is.Zero);
    }

    [Test]
    public async Task ReopenSameDialog_ReconnectsCloseSourceWithoutDuplicateSubscriptions()
    {
        // Arrange
        var source = new CloseSource();
        var state = new DialogOverlayViewModel();
        var dialog = new OverlayDialog { DataContext = source };
        var first = state.ShowAsync(dialog);
        source.Request();
        await first;

        // Act
        var second = state.ShowAsync(dialog);

        // Assert
        Assert.That(source.SubscriberCount, Is.EqualTo(1));
        Assert.That(second.IsCompleted, Is.False);

        // Act
        source.Request();
        await second;

        // Assert
        Assert.That(source.SubscriberCount, Is.Zero);
        Assert.That(state.IsOpen, Is.False);
    }

    [Test]
    public void ClearDataContext_DisconnectsCloseSource()
    {
        // Arrange
        var source = new CloseSource();
        var dialog = new OverlayDialog { DataContext = source };

        // Act
        dialog.DataContext = null;

        // Assert
        Assert.That(source.SubscriberCount, Is.Zero);
    }

    [Test]
    public async Task CachedParentCompletesWhileChildIsOpen_ClosesParentWithoutClosingChild()
    {
        // Arrange
        var source = new CloseSource();
        var state = new DialogOverlayViewModel();
        var parent = new OverlayDialog { DataContext = source };
        var child = new OverlayDialog();
        var parentTask = state.ShowAsync(parent);
        var childTask = state.ShowAsync(child);

        // Act
        source.Request();
        await parentTask;

        // Assert
        Assert.That(state.ActiveDialog, Is.SameAs(child));
        Assert.That(childTask.IsCompleted, Is.False);
        Assert.That(source.SubscriberCount, Is.Zero);

        // Act
        child.Close();
        await childTask;

        // Assert
        Assert.That(state.IsOpen, Is.False);
    }

    [Test]
    public async Task ShowDialog_WaitsUntilClosedAndClearsOverlay()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var dialog = new OverlayDialog();

        // Act
        var shown = host.ShowAsync(dialog);

        // Assert
        Assert.That(host.ActiveDialog, Is.SameAs(dialog));
        Assert.That(host.IsOpen, Is.True);
        Assert.That(shown.IsCompleted, Is.False);

        // Act
        dialog.Close();
        await shown;

        // Assert
        Assert.That(host.ActiveDialog, Is.Null);
        Assert.That(host.IsOpen, Is.False);
    }

    [Test]
    public async Task CloseNestedDialog_RestoresParentWithoutCompletingItsTask()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var parent = new OverlayDialog();
        var error = new OverlayDialog();
        var parentTask = host.ShowAsync(parent);
        var errorTask = host.ShowAsync(error);

        // Act
        host.DismissCommand.Execute(null);
        await errorTask;

        // Assert
        Assert.That(host.ActiveDialog, Is.SameAs(parent));
        Assert.That(host.IsOpen, Is.True);
        Assert.That(parentTask.IsCompleted, Is.False);

        // Act
        host.DismissCommand.Execute(null);
        await parentTask;

        // Assert
        Assert.That(host.IsOpen, Is.False);
    }

    [Test]
    public async Task ParentClosesWhileChildIsOpen_ChildRemainsActive()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var parent = new OverlayDialog();
        var child = new OverlayDialog();
        var parentTask = host.ShowAsync(parent);
        var childTask = host.ShowAsync(child);

        // Act
        parent.Close();
        await parentTask;

        // Assert
        Assert.That(host.ActiveDialog, Is.SameAs(child));
        Assert.That(childTask.IsCompleted, Is.False);

        // Act
        child.Close();
        await childTask;

        // Assert
        Assert.That(host.IsOpen, Is.False);
    }

    [Test]
    public async Task DismissBusyDialog_DoesNotCloseUntilDismissalIsAllowed()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var dialog = new OverlayDialog { CanDismiss = false };
        var shown = host.ShowAsync(dialog);

        // Act
        host.DismissCommand.Execute(null);

        // Assert
        Assert.That(shown.IsCompleted, Is.False);
        Assert.That(host.ActiveDialog, Is.SameAs(dialog));

        // Act
        dialog.CanDismiss = true;
        host.DismissCommand.Execute(null);
        await shown;

        // Assert
        Assert.That(host.IsOpen, Is.False);
    }

    [Test]
    public async Task ProgrammaticCloseWhileDismissalIsBlocked_CompletesDialog()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var dialog = new OverlayDialog { CanDismiss = false };
        var shown = host.ShowAsync(dialog);

        // Act
        dialog.Close();
        await shown;

        // Assert
        Assert.That(host.IsOpen, Is.False,
            "Completion of processing may close the dialog before IsRunning is reset.");
    }

    [Test]
    public async Task ClosingIsCancelled_KeepsDialogAndTaskOpen()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var dialog = new OverlayDialog();
        var busy = true;
        dialog.Closing += (_, e) => e.Cancel = busy;
        var shown = host.ShowAsync(dialog);

        // Act
        dialog.Close();

        // Assert
        Assert.That(shown.IsCompleted, Is.False);
        Assert.That(host.ActiveDialog, Is.SameAs(dialog));

        // Act
        busy = false;
        dialog.Close();
        await shown;

        // Assert
        Assert.That(host.IsOpen, Is.False);
    }

    [Test]
    public async Task ShowSameDialogTwice_RejectsDuplicateWithoutChangingStack()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var dialog = new OverlayDialog();
        var shown = host.ShowAsync(dialog);

        // Act
        var showAgain = () => host.ShowAsync(dialog);

        // Assert
        Assert.Throws<InvalidOperationException>(() => showAgain());
        Assert.That(host.ActiveDialog, Is.SameAs(dialog));

        // Act
        dialog.Close();
        await shown;

        // Assert
        Assert.That(host.IsOpen, Is.False);
    }

    [Test]
    public async Task ClosedDialogClosesAgain_DoesNotAffectNextDialog()
    {
        // Arrange
        var host = new DialogOverlayViewModel();
        var oldDialog = new OverlayDialog();
        var oldTask = host.ShowAsync(oldDialog);
        oldDialog.Close();
        await oldTask;
        var next = new OverlayDialog();
        var nextTask = host.ShowAsync(next);

        // Act
        oldDialog.Close();

        // Assert
        Assert.That(host.ActiveDialog, Is.SameAs(next));
        Assert.That(nextTask.IsCompleted, Is.False);

        // Act
        next.Close();
        await nextTask;

        // Assert
        Assert.That(host.IsOpen, Is.False);
    }

    [Test]
    public void ReopenCachedAutoTagViewModel_DoesNotRetainOldDialogSubscription()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var vm = new AutoTagDialogViewModel(Substitute.For<IMarkiratorService>(), configuration);
        var oldDialog = new AutoTagDialog(vm);
        var oldCloseCount = 0;
        oldDialog.Closed += (_, _) => oldCloseCount++;
        oldDialog.Close();
        var next = new AutoTagDialog(vm);
        var nextCloseCount = 0;
        next.Closed += (_, _) => nextCloseCount++;

        // Act
        vm.CloseCommand.Execute(null);

        // Assert
        Assert.That(oldCloseCount, Is.EqualTo(1));
        Assert.That(nextCloseCount, Is.EqualTo(1));
    }

    [Test]
    public void ConfirmDialogDismissal_DoesNotConfirmDestructiveAction()
    {
        // Arrange
        var dialog = new ConfirmDialog("Delete files?");
        var vm = (ConfirmDialogViewModel)dialog.DataContext!;
        var closed = false;
        dialog.Closed += (_, _) => closed = true;

        // Act
        dialog.Dismiss();

        // Assert
        Assert.That(closed, Is.True);
        Assert.That(vm.IsConfirmed, Is.False);
    }

    [Test]
    public async Task AnyOverlayIsOpen_BlocksManualTaggingUntilClosed()
    {
        // Arrange
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().Build();
        var service = Substitute.For<IMarkiratorService>();
        service.GetAllGalleries().Returns(Task.FromResult(Array.Empty<Gallery>()));
        service.GetAllTags().Returns(Task.FromResult(Array.Empty<string>()));
        var vm = new MainWindowViewModel(service, configuration) { IsPreviewVisible = false };
        var file = new FileInfoViewModel(new Core.GalleryManagement.Model.FileInfo
        {
            Id = Guid.NewGuid(),
            FilePath = @"C:\photos\image.jpg"
        });
        vm.Files.Add(file);
        vm.SelectedFile = file;
        var dialog = new OverlayDialog();
        var shown = vm.Dialogs.ShowAsync(dialog);

        // Act
        await vm.ApplyManualTagAsync(TaggingHotkey.Presets[0], [file]);

        // Assert
        Assert.That(vm.CanApplyManualTag, Is.False);
        await service.DidNotReceive().CreateOrUpdateFileAttribute(
            Arg.Any<Core.UseCases.FileAttributes.CreateOrUpdateFileAttribute.CreateOrUpdateFileAttribute_Params>());

        // Act
        dialog.Close();
        await shown;

        // Assert
        Assert.That(vm.CanApplyManualTag, Is.True);
    }

    [TestCase(null, false)]
    [TestCase("", false)]
    [TestCase("How this dialog works.", true)]
    public async Task DialogHelp_HeaderButtonIsVisibleOnlyWhenHelpIsProvided(string? helpText, bool expectedVisible)
    {
        // Arrange
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var dialog = new OverlayDialog { HelpText = helpText, CanDismiss = false };

        // Act
        var shown = state.ShowAsync(dialog);
        var button = host.FindControl<Button>("HelpButton")!;

        // Assert
        Assert.That(button.IsVisible, Is.EqualTo(expectedVisible));
        Assert.That(button.IsEnabled, Is.True, "Help remains available while processing blocks dismissal.");
        Assert.That(host.GetLogicalDescendants().OfType<Button>(), Is.EqualTo(new[] { button }),
            "The shared header must not contain a duplicate close button.");

        // Act
        dialog.Close();
        await shown;

        // Assert
        Assert.That(state.IsOpen, Is.False);
    }

    [Test]
    public async Task NestedDialog_HeaderHelpFollowsActiveDialogAndRestoresParentHelp()
    {
        // Arrange
        var state = new DialogOverlayViewModel();
        var host = new DialogOverlayHost { DataContext = state };
        var parent = new OverlayDialog { HelpText = "Parent help" };
        var child = new OverlayDialog();
        var parentTask = state.ShowAsync(parent);
        var button = host.FindControl<Button>("HelpButton")!;

        // Act
        var childTask = state.ShowAsync(child);

        // Assert
        Assert.That(button.IsVisible, Is.False);

        // Act
        child.Close();
        await childTask;

        // Assert
        Assert.That(button.IsVisible, Is.True);

        // Act
        parent.HelpText = "";

        // Assert
        Assert.That(button.IsVisible, Is.False);

        // Act
        parent.Close();
        await parentTask;

        // Assert
        Assert.That(state.IsOpen, Is.False);
    }

    [TestCase(typeof(ClipGroupingDialog), "CLIP ViT-B/32")]
    [TestCase(typeof(PerceptualGroupingDialog), "candidate duplicates")]
    public void GroupingDialog_ProvidesHelpForSharedHeaderInsteadOfFooterButton(Type dialogType, string expectedText)
    {
        // Arrange
        var dialog = (OverlayDialog)Activator.CreateInstance(dialogType)!;

        // Act
        var footerHelp = dialog.GetLogicalDescendants().OfType<Button>()
            .Where(button => button.Classes.Contains("help")).ToArray();

        // Assert
        Assert.That(dialog.HelpText, Does.Contain(expectedText));
        Assert.That(footerHelp, Is.Empty);
    }

    [Test]
    public void ApplicationDialogs_AreOverlayControlsInsteadOfWindows()
    {
        // Arrange
        var dialogs = typeof(MainWindow).Assembly.GetTypes()
            .Where(type => type.Name.EndsWith("Dialog", StringComparison.Ordinal)
                && type.Namespace == typeof(MainWindow).Namespace).ToArray();

        // Act
        var nativeWindows = dialogs.Where(type => !typeof(OverlayDialog).IsAssignableFrom(type)).ToArray();

        // Assert
        Assert.That(dialogs, Has.Length.EqualTo(20)); // 19 dialogs and their common base.
        Assert.That(nativeWindows, Is.Empty);
        Assert.That(typeof(Window).IsAssignableFrom(typeof(OverlayDialog)), Is.False);
    }

    private sealed class CloseSource : IDialogCloseSource
    {
        private EventHandler? _requestClose;
        public int SubscriberCount { get; private set; }

        public event EventHandler? RequestClose
        {
            add { _requestClose += value; SubscriberCount++; }
            remove { _requestClose -= value; SubscriberCount--; }
        }

        public void Request() => _requestClose?.Invoke(this, EventArgs.Empty);
    }
}

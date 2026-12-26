using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Markirator.App.Behaviors;

public sealed class TreeViewScrollBehavior : AvaloniaObject
{
    public static readonly AttachedProperty<bool> PreserveHorizontalOffsetProperty =
        AvaloniaProperty.RegisterAttached<TreeViewScrollBehavior, Control, bool>("PreserveHorizontalOffset");

    static TreeViewScrollBehavior()
    {
        PreserveHorizontalOffsetProperty.Changed.AddClassHandler<Control>((control, change) =>
        {
            if (change.NewValue is true)
            {
                control.AddHandler(Control.RequestBringIntoViewEvent, OnRequestBringIntoView, RoutingStrategies.Bubble);
            }
            else
            {
                control.RemoveHandler(Control.RequestBringIntoViewEvent, OnRequestBringIntoView);
            }
        });
    }

    public static bool GetPreserveHorizontalOffset(Control control) =>
        control.GetValue(PreserveHorizontalOffsetProperty);

    public static void SetPreserveHorizontalOffset(Control control, bool value) =>
        control.SetValue(PreserveHorizontalOffsetProperty, value);

    private static void OnRequestBringIntoView(object? sender, RequestBringIntoViewEventArgs e)
    {
        if (sender is not Control control || e.TargetObject is not { } target)
            return;

        var presenter = control.FindAncestorOfType<ScrollContentPresenter>();
        var viewportOrigin = presenter?.TranslatePoint(default, target);
        if (presenter is null || viewportOrigin is null)
            return;

        // Run on the root ItemsPresenter, after TreeViewItem has substituted its header bounds
        // but before ScrollContentPresenter scrolls. A point inside the current horizontal
        // viewport never requests horizontal movement; the vertical bounds remain unchanged.
        e.TargetRect = new Rect(
            viewportOrigin.Value.X + presenter.Viewport.Width / 2,
            e.TargetRect.Y,
            width: 0,
            height: e.TargetRect.Height);
    }
}

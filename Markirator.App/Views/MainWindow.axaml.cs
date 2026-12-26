using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Markirator.App.ViewModels.Files;
using Markirator.App.ViewModels.Galleries;
using Markirator.App.ViewModels.MainWindow;
using Markirator.App.ViewModels.Sets;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Markirator.App.Views
{
    public partial class MainWindow : Window
    {
        private const string ScoreColumnHeader = "Score";
        private readonly HashSet<Key> _pressedTaggingKeys = [];
        private static readonly DataFormat<string> SetDragFormat = DataFormat.CreateStringApplicationFormat("markirator-set");
        private SetNodeViewModel? _setDragCandidate;
        private SetNodeViewModel? _draggedSet;
        private Point _setDragStart;

        public MainWindow()
        {
            InitializeComponent();

            BindColumnVisibility(ScoreColumnHeader, nameof(MainWindowViewModel.IsScoreVisible));
            BindColumnVisibility("Group", nameof(MainWindowViewModel.HasImageGroups));

            // Tunneling: this handler must run before a grid cell marks the event as handled
            FilesDataGrid.AddHandler(PointerPressedEvent, OnDataGridPointerPressed, RoutingStrategies.Tunnel);
            AttributesDataGrid.AddHandler(PointerPressedEvent, OnDataGridPointerPressed, RoutingStrategies.Tunnel);
            GalleryTreeView.AddHandler(PointerPressedEvent, OnGalleryTreePointerPressed, RoutingStrategies.Tunnel);
            SetsTreeView.AddHandler(PointerPressedEvent, OnSetTreePointerPressed, RoutingStrategies.Tunnel);
            SetsTreeView.AddHandler(PointerMovedEvent, OnSetTreePointerMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
            SetsTreeView.AddHandler(PointerReleasedEvent, (_, _) => _setDragCandidate = null,
                RoutingStrategies.Tunnel, handledEventsToo: true);
            foreach (var target in new Control[] { SetsTreeView, SetsRootDropTarget })
            {
                target.AddHandler(DragDrop.DragEnterEvent, OnSetDragOver);
                target.AddHandler(DragDrop.DragOverEvent, OnSetDragOver);
                target.AddHandler(DragDrop.DropEvent, OnSetDrop);
                target.AddHandler(DragDrop.DragLeaveEvent, (_, _) =>
                {
                    if (DataContext is MainWindowViewModel vm)
                        vm.ClearSetDropTarget();
                });
            }

            AddHandler(KeyDownEvent, OnManualTaggingKeyDown, RoutingStrategies.Tunnel);
            AddHandler(KeyUpEvent, (_, e) => _pressedTaggingKeys.Remove(e.Key), RoutingStrategies.Tunnel, handledEventsToo: true);
            Deactivated += (_, _) => _pressedTaggingKeys.Clear();
        }

        private async void OnManualTaggingKeyDown(object? sender, KeyEventArgs e)
        {
            if (DataContext is MainWindowViewModel { Dialogs.IsOpen: true } overlayOwner)
            {
                if (e.Key == Key.Escape && e.KeyModifiers == KeyModifiers.None)
                {
                    overlayOwner.Dialogs.DismissCommand.Execute(null);
                    e.Handled = true;
                }
                return;
            }

            // Shortcuts must not interfere with text editing, autocomplete, or settings fields.
            if (_pressedTaggingKeys.Contains(e.Key))
            {
                e.Handled = true;
                return;
            }
            if (e.Handled || DataContext is not MainWindowViewModel vm)
                return;
            if (e.Source is Visual source && source.GetSelfAndVisualAncestors()
                .Any(v => v is TextBox or AutoCompleteBox or NumericUpDown))
                return;

            var hotkey = vm.FindTaggingHotkey(e.Key, e.KeyModifiers);
            if (hotkey == null)
                return;

            _pressedTaggingKeys.Add(e.Key);
            e.Handled = true;
            if (!vm.CanApplyManualTag)
                return;
            var orderedFiles = FilesDataGrid.CollectionView.Cast<FileInfoViewModel>().ToArray();
            await vm.ApplyManualTagAsync(hotkey, orderedFiles);
            if (vm.SelectedFile is { } selected)
            {
                FilesDataGrid.SelectedItems.Clear();
                FilesDataGrid.SelectedItem = selected;
                FilesDataGrid.ScrollIntoView(selected, null);
                FilesDataGrid.Focus();
            }
        }

        protected override void OnClosing(WindowClosingEventArgs e)
        {
            if (DataContext is MainWindowViewModel { Dialogs.IsOpen: true } vm)
            {
                vm.Dialogs.DismissCommand.Execute(null);
                e.Cancel = true;
            }
            base.OnClosing(e);
        }

        /// <summary>
        /// A DataGrid column is not a Control: it has neither a DataContext nor an x:Name field,
        /// so find it by its header and specify the binding source explicitly
        /// </summary>
        private void BindColumnVisibility(string header, string visibilityProperty)
        {
            var column = FilesDataGrid.Columns.First(x => Equals(x.Header, header));

            column.Bind(DataGridColumn.IsVisibleProperty, new Binding
            {
                Source = FilesDataGrid,
                Path = $"DataContext.{visibilityProperty}",
                FallbackValue = false,
            });
        }

        /// <summary>
        /// DataGrid does not change selection on right-click, so handle it explicitly:
        /// clicking outside the current selection selects the row under the pointer (File Explorer behavior)
        /// </summary>
        private void OnDataGridPointerPressed(object? sender, PointerPressedEventArgs e)
        {
            if (sender is not DataGrid dataGrid || !e.GetCurrentPoint(dataGrid).Properties.IsRightButtonPressed)
                return;

            var row = (e.Source as Visual)?.FindAncestorOfType<DataGridRow>(includeSelf: true);
            if (row?.DataContext is not { } item)
                return;

            if (!dataGrid.SelectedItems.Contains(item))
                dataGrid.SelectedItem = item;
        }

        private void OnGalleryTreePointerPressed(object? sender, PointerPressedEventArgs e)
        {
            var item = (e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true);
            if (item?.DataContext is GalleryNodeViewModel node && DataContext is MainWindowViewModel vm)
                vm.ActivateGalleryNode(node);
        }

        private void OnSetTreePointerPressed(object? sender, PointerPressedEventArgs e)
        {
            _setDragCandidate = null;
            var item = (e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true);
            if (item?.DataContext is SetNodeViewModel node)
            {
                if (DataContext is MainWindowViewModel vm)
                    vm.ActivateSetNode(node);
                if (e.GetCurrentPoint(SetsTreeView).Properties.IsRightButtonPressed)
                    SetsTreeView.SelectedItem = node;
                if (e.GetCurrentPoint(SetsTreeView).Properties.IsLeftButtonPressed
                    && (e.Source as Visual)?.FindAncestorOfType<ToggleButton>(includeSelf: true) == null)
                {
                    _setDragCandidate = node;
                    _setDragStart = e.GetPosition(SetsTreeView);
                }
            }
        }

        private async void OnSetTreePointerMoved(object? sender, PointerEventArgs e)
        {
            if (_draggedSet != null || _setDragCandidate is not { } node)
                return;
            if (!e.GetCurrentPoint(SetsTreeView).Properties.IsLeftButtonPressed)
            {
                _setDragCandidate = null;
                return;
            }
            var delta = e.GetPosition(SetsTreeView) - _setDragStart;
            if ((Math.Abs(delta.X) < 6 && Math.Abs(delta.Y) < 6)
                || DataContext is not MainWindowViewModel vm || !vm.CanDragSet(node))
                return;
            _setDragCandidate = null;
            _draggedSet = node;
            e.Handled = true;
            try
            {
                using var data = new DataTransfer();
                data.Add(DataTransferItem.Create(SetDragFormat, node.Id.ToString()));
                await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
            }
            catch (Exception ex)
            {
                NLog.LogManager.GetCurrentClassLogger().Error(ex, "Set drag failed.");
            }
            finally
            {
                _draggedSet = null;
                vm.ClearSetDropTarget();
            }
        }

        private SetNodeViewModel? GetSetDropParent(object? sender, DragEventArgs e) =>
            sender == SetsRootDropTarget ? null :
                ((e.Source as Visual)?.FindAncestorOfType<TreeViewItem>(includeSelf: true)?.DataContext as SetNodeViewModel);

        private void OnSetDragOver(object? sender, DragEventArgs e)
        {
            e.DragEffects = DragDropEffects.None;
            if (DataContext is MainWindowViewModel vm)
            {
                vm.ClearSetDropTarget();
                // Only this window's active set drag is accepted, never files or external data.
                if (_draggedSet is { } node && e.DataTransfer.TryGetValue(SetDragFormat) == node.Id.ToString()
                    && vm.PreviewSetMove(node, GetSetDropParent(sender, e)))
                    e.DragEffects = DragDropEffects.Move;
            }
            e.Handled = true;
        }

        private async void OnSetDrop(object? sender, DragEventArgs e)
        {
            e.Handled = true;
            e.DragEffects = DragDropEffects.None;
            if (DataContext is not MainWindowViewModel vm)
                return;
            vm.ClearSetDropTarget();
            if (_draggedSet is not { } node || e.DataTransfer.TryGetValue(SetDragFormat) != node.Id.ToString())
                return;
            var parent = GetSetDropParent(sender, e);
            if (!vm.CanMoveSet(node, parent))
                return;
            e.DragEffects = DragDropEffects.Move;
            await vm.MoveSetAsync(node, parent);
        }

        private void OnFilesSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (sender is DataGrid dataGrid && dataGrid.DataContext is MainWindowViewModel vm)
                vm.UpdateSelectedFiles(dataGrid.SelectedItems.Cast<FileInfoViewModel>());
        }

        private void OnAttributesSelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            if (sender is DataGrid dataGrid && dataGrid.DataContext is MainWindowViewModel vm)
                vm.UpdateSelectedAttributes(dataGrid.SelectedItems.Cast<FileAttributeViewModel>());
        }

        private void OnAttributesDataGridDoubleTapped(object? sender, TappedEventArgs e)
        {
            if (sender is DataGrid dataGrid &&
                dataGrid.DataContext is MainWindowViewModel vm &&
                dataGrid.SelectedItem is FileAttributeViewModel attribute &&
                vm.EditAttributeCommand.CanExecute(attribute))
            {
                vm.EditAttributeCommand.Execute(attribute);
            }
        }
    }
}

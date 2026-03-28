using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Soulpad.ViewModels;

namespace Soulpad.Views;

public partial class SidebarView : UserControl
{
    private TreeView? _treeView;
    private SidebarViewModel? _viewModel;
    private bool _isSyncingSelection;

    public SidebarView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(System.EventArgs e)
    {
        base.OnDataContextChanged(e);

        if (_viewModel != null)
            _viewModel.PropertyChanged -= OnViewModelPropertyChanged;

        _treeView = this.FindControl<TreeView>("EntryTreeView");
        _viewModel = DataContext as SidebarViewModel;

        if (_treeView != null)
        {
            _treeView.SelectionChanged += (_, args) =>
            {
                if (_isSyncingSelection) return;

                if (_viewModel != null && args.AddedItems.Count > 0)
                {
                    if (args.AddedItems[0] is SidebarEntryNode entryNode)
                    {
                        _viewModel.SelectedNode = entryNode;
                    }
                    else
                    {
                        // Non-entry node clicked (year/month) — revert to current entry
                        _isSyncingSelection = true;
                        _treeView.SelectedItem = _viewModel.SelectedNode;
                        _isSyncingSelection = false;
                    }
                }
            };

            // Single-click to expand/collapse year and month nodes
            _treeView.AddHandler(PointerPressedEvent, OnTreeViewPointerPressed, handledEventsToo: true);
        }

        if (_viewModel != null)
            _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnTreeViewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        // Walk up from the clicked element to find the TreeViewItem
        var source = e.Source as Avalonia.Visual;

        // If the click landed on the built-in expander toggle, ignore it —
        // the TreeViewItem already handles expand/collapse for that.
        if (source?.FindAncestorOfType<ToggleButton>(includeSelf: true) != null)
            return;

        var treeViewItem = source?.FindAncestorOfType<TreeViewItem>();
        if (treeViewItem == null) return;

        // Only toggle for group nodes (year/month), not leaf entries
        if (treeViewItem.DataContext is SidebarYearNode or SidebarMonthNode)
        {
            treeViewItem.IsExpanded = !treeViewItem.IsExpanded;
            e.Handled = true;
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SidebarViewModel.SelectedNode) && _treeView != null && _viewModel != null)
        {
            if (_treeView.SelectedItem != _viewModel.SelectedNode)
            {
                _isSyncingSelection = true;
                _treeView.SelectedItem = _viewModel.SelectedNode;
                _isSyncingSelection = false;
            }
        }
    }
}

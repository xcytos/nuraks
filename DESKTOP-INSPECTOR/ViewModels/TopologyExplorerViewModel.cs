using CommunityToolkit.Mvvm.ComponentModel;
using NurAks.DesktopInspector.Core.Models;
using System.Collections.ObjectModel;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// ViewModel for the Topology Explorer tree (spec §8).
/// Manages the tree of WindowTreeNode wrappers for the MVVM tree view.
/// </summary>
public partial class TopologyExplorerViewModel : ObservableRecipient, ISupportInitialize
{
    public ObservableCollection<TreeNodeViewModel> TreeNodes { get; } = new();
    public TreeNodeViewModel? SelectedNode { get; set; }

    private readonly ObservableCollection<string> _filterChips = new();
    public ReadOnlyObservableCollection<string> FilterChips { get; }

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private int _windowCount;

    [ObservableProperty]
    private bool _isSearching;

    public TopologyExplorerViewModel()
    {
        FilterChips = new ReadOnlyObservableCollection<string>(_filterChips);
    }

    public void Initialize(IServiceProvider services)
    {
    }

    public void UpdateSnapshot(TopologySnapshot? snapshot, IntPtr? preserveHwnd)
    {
        TreeNodes.Clear();
        WindowCount = 0;

        if (snapshot == null) return;

        var desktopNode = new TreeNodeViewModel(new WindowRecord
        {
            HWND = IntPtr.Zero,
            Title = "Windows Desktop",
            ClassName = "Desktop",
            Depth = 0,
            Children = snapshot.Windows.Where(w => w.IsTopLevel).Select(w => w.HWND).ToList()
        }, isRoot: true);

        BuildTreeFromWindows(desktopNode, snapshot.Windows, preserveHwnd);
        TreeNodes.Add(desktopNode);
        WindowCount = snapshot.Windows.Count;

        if (preserveHwnd.HasValue)
            FindAndSelectNode(desktopNode, preserveHwnd.Value);
    }

    private void BuildTreeFromWindows(TreeNodeViewModel parent, List<WindowRecord> allWindows, IntPtr? preserveHwnd)
    {
        var children = allWindows.Where(w => w.ParentHWND == parent.Hwnd).ToList();
        foreach (var child in children)
        {
            var childNode = new TreeNodeViewModel(child, false);
            parent.Children.Add(childNode);
            BuildTreeFromWindows(childNode, allWindows, preserveHwnd);
        }
        parent.ChildCount = parent.Children.Count;
    }

    private void FindAndSelectNode(TreeNodeViewModel node, IntPtr hwnd)
    {
        if (node.Hwnd == hwnd)
        {
            SelectedNode = node;
            return;
        }
        foreach (var child in node.Children)
        {
            FindAndSelectNode(child, hwnd);
            if (SelectedNode != null) return;
        }
    }
}

public partial class TreeNodeViewModel : ObservableRecipient
{
    public IntPtr Hwnd { get; }
    public string Header { get; }
    public string ClassName { get; }
    public uint ProcessId { get; }
    public bool IsVisible { get; }
    public bool IsTopLevel { get; }
    public int ChildCount { get; set; }
    public ObservableCollection<TreeNodeViewModel> Children { get; } = new();
    public TreeNodeViewModel? Parent { get; }
    public bool IsExpanded { get; set; } = false;
    public string BadgeText { get; }

    public TreeNodeViewModel(WindowRecord record, bool isRoot = false)
    {
        Hwnd = record.HWND;
        Header = record.Title ?? record.ClassName ?? "(no title)";
        ClassName = record.ClassName ?? string.Empty;
        ProcessId = record.ProcessId;
        IsVisible = record.IsVisible;
        IsTopLevel = record.IsTopLevel;

        var badges = new List<string>();
        if (IsTopLevel) badges.Add("TOP-LEVEL");
        if (record.WindowState == WindowStateEnum.Minimized) badges.Add("MIN");
        if (record.WindowState == WindowStateEnum.Maximized) badges.Add("MAX");
        if (!IsVisible) badges.Add("HIDDEN");
        if (record.IsLayered) badges.Add("LAYERED");
        if (badges.Count == 0) badges.Add(isRoot ? "DESKTOP" : "WINDOW");
        BadgeText = string.Join(", ", badges);
    }
}


using CommunityToolkit.Mvvm.ComponentModel;
using NurAks.DesktopInspector.Core.Models;
using System.Collections.ObjectModel;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// ViewModel for the Property Inspector (spec §9: groups A-I).
/// Displays detailed properties grouped by category.
/// </summary>
public partial class PropertyGroupViewModel : ObservableRecipient
{
    public string Title { get; }
    public ObservableCollection<PropertyItemViewModel> Properties { get; } = new();

    public PropertyGroupViewModel(string title)
    {
        Title = title;
    }
}

public partial class PropertyItemViewModel : ObservableRecipient
{
    public string Label { get; }
    public string Value { get; }
    public string? Provenance { get; }
    public bool IsUnavailable { get; }

    public PropertyItemViewModel(string label, string value, string? provenance = null, bool unavailable = false)
    {
        Label = label;
        Value = value;
        Provenance = provenance;
        IsUnavailable = unavailable;
    }
}

public partial class PropertyInspectorViewModel : ObservableRecipient, ISupportInitialize
{
    private readonly ObservableCollection<PropertyGroupViewModel> _groups = new();
    public ReadOnlyObservableCollection<PropertyGroupViewModel> Groups { get; }

    [ObservableProperty]
    private WindowRecord? _selectedWindow;

    public PropertyInspectorViewModel()
    {
        Groups = new ReadOnlyObservableCollection<PropertyGroupViewModel>(_groups);
        BuildDefaultGroups();
    }

    public void Initialize(IServiceProvider services) { }

    public void UpdateSelection(WindowRecord? window)
    {
        SelectedWindow = window;
        if (window == null) return;

        PopulateGroups(window);
    }

    private void BuildDefaultGroups()
    {
        _groups.Add(new PropertyGroupViewModel("A. Identity"));
        _groups.Add(new PropertyGroupViewModel("B. Hierarchy"));
        _groups.Add(new PropertyGroupViewModel("C. Geometry"));
        _groups.Add(new PropertyGroupViewModel("D. State"));
        _groups.Add(new PropertyGroupViewModel("E. Styles"));
        _groups.Add(new PropertyGroupViewModel("F. Z-Order"));
        _groups.Add(new PropertyGroupViewModel("G. Rendering / Composition"));
        _groups.Add(new PropertyGroupViewModel("H. Diagnostics"));
        _groups.Add(new PropertyGroupViewModel("I. Events"));
    }

    private void PopulateGroups(WindowRecord w)
    {
        // Clear all
        foreach (var g in _groups)
            g.Properties.Clear();

        // A. Identity (spec §9.A)
        _groups[0].Properties.Add(new PropertyItemViewModel(
            "HWND", $"0x{(long)w.HWND:X8}", "GetWindow/GetWindowThreadProcessId"));
        _groups[0].Properties.Add(new PropertyItemViewModel("Title", w.Title ?? "(empty)", "GetWindowText"));
        _groups[0].Properties.Add(new PropertyItemViewModel("Class", w.ClassName ?? "(empty)", "GetClassName"));
        _groups[0].Properties.Add(new PropertyItemViewModel("PID", w.ProcessId.ToString(), "GetWindowThreadProcessId"));
        _groups[0].Properties.Add(new PropertyItemViewModel("Process", w.ProcessName ?? "Unknown", "GetProcessImageFileName"));
        _groups[0].Properties.Add(new PropertyItemViewModel("Process Path", w.ProcessPath ?? "(unavailable)",
            w.ProcessPath == null ? "Unavailable" : "QueryFullProcessImageName"));
        _groups[0].Properties.Add(new PropertyItemViewModel("Thread ID", w.ThreadId.ToString(), "GetWindowThreadProcessId"));
        _groups[0].Properties.Add(new PropertyItemViewModel("Window Proc",
            w.WindowProc != IntPtr.Zero ? $"0x{(long)w.WindowProc:X}" : "(unavailable)", "GetWindowLongPtr(GWL_WNDPROC)"));

        // B. Hierarchy (spec §9.B)
        _groups[1].Properties.Add(new PropertyItemViewModel(
            "Parent HWND", w.ParentHWND != IntPtr.Zero ? $"0x{(long)w.ParentHWND:X8}" : "(none)", "GetParent"));
        _groups[1].Properties.Add(new PropertyItemViewModel(
            "Owner HWND", w.OwnerHWND != IntPtr.Zero ? $"0x{(long)w.OwnerHWND:X8}" : "(none)", "GetWindow(GW_OWNER)"));
        _groups[1].Properties.Add(new PropertyItemViewModel(
            "Root Ancestor", w.RootAncestor != IntPtr.Zero ? $"0x{(long)w.RootAncestor:X8}" : "(none)", "GetAncestor(GA_ROOT)"));
        _groups[1].Properties.Add(new PropertyItemViewModel("Children", w.Children.Count.ToString(), "EnumChildWindows"));
        _groups[1].Properties.Add(new PropertyItemViewModel("Descendants", w.Descendants.Count.ToString(), "Recursive EnumChildWindows"));
        _groups[1].Properties.Add(new PropertyItemViewModel(
            "Prev Sibling", w.PrevSibling != IntPtr.Zero ? $"0x{(long)w.PrevSibling:X8}" : "(none)", "GetWindow(GW_HWNDPREV)"));
        _groups[1].Properties.Add(new PropertyItemViewModel(
            "Next Sibling", w.NextSibling != IntPtr.Zero ? $"0x{(long)w.NextSibling:X8}" : "(none)", "GetWindow(GW_HWNDNEXT)"));

        // C. Geometry (spec §9.C)
        _groups[2].Properties.Add(new PropertyItemViewModel(
            "Window Rect", $"{w.WindowRect.Left},{w.WindowRect.Top},{w.WindowRect.Right},{w.WindowRect.Bottom}", "GetWindowRect"));
        _groups[2].Properties.Add(new PropertyItemViewModel(
            "Width x Height", $"{w.Width} x {w.Height}", "Computed from WindowRect"));
        _groups[2].Properties.Add(new PropertyItemViewModel(
            "Client Rect", $"{w.ClientRect.Left},{w.ClientRect.Top},{w.ClientRect.Right},{w.ClientRect.Bottom}", "GetClientRect"));
        _groups[2].Properties.Add(new PropertyItemViewModel(
            "Monitor", w.Monitor ?? "(unavailable)", "MonitorFromWindow + GetMonitorInfo"));
        _groups[2].Properties.Add(new PropertyItemViewModel("DPI", w.Dpi.ToString(), "GetDpiForWindow"));
        if (w.ClippingRegion.HasValue)
        {
            var cr = w.ClippingRegion.Value;
            _groups[2].Properties.Add(new PropertyItemViewModel(
                "Clip Region", $"{cr.Left},{cr.Top},{cr.Right},{cr.Bottom}", "GetClipBox"));
        }

        // D. State (spec §9.D)
        _groups[3].Properties.Add(new PropertyItemViewModel("Visible", w.IsVisible.ToString(), "IsWindowVisible"));
        _groups[3].Properties.Add(new PropertyItemViewModel("Enabled", w.IsEnabled.ToString(), "IsWindowEnabled"));
        _groups[3].Properties.Add(new PropertyItemViewModel("Minimized", w.IsMinimized.ToString(), "IsIconic"));
        _groups[3].Properties.Add(new PropertyItemViewModel("Maximized", w.IsMaximized.ToString(), "IsZoomed"));
        _groups[3].Properties.Add(new PropertyItemViewModel("TopMost", w.IsTopMost.ToString(), "WS_EX_TOPMOST check"));
        _groups[3].Properties.Add(new PropertyItemViewModel("State", w.WindowState.ToString(), "Inferred from API results"));

        // E. Styles (spec §9.E)
        _groups[4].Properties.Add(new PropertyItemViewModel("Style (hex)", $"0x{w.Style:X8}", "GetWindowLongPtr(GWL_STYLE)"));
        _groups[4].Properties.Add(new PropertyItemViewModel("ExStyle (hex)", $"0x{w.ExStyle:X8}", "GetWindowLongPtr(GWL_EXSTYLE)"));
        if (w.DecodedStyleFlags != null)
        {
            _groups[4].Properties.Add(new PropertyItemViewModel("Style Flags",
                string.Join(", ", w.DecodedStyleFlags.Where(f => f.IsSet).Select(f => f.Name)), "Decoded"));
        }
        if (w.DecodedExStyleFlags != null)
        {
            _groups[4].Properties.Add(new PropertyItemViewModel("ExStyle Flags",
                string.Join(", ", w.DecodedExStyleFlags.Where(f => f.IsSet).Select(f => f.Name)), "Decoded"));
        }

        // F. Z-Order (spec §9.F)
        _groups[5].Properties.Add(new PropertyItemViewModel("Z-Order Index", w.ZOrderIndex.ToString(), "EnumWindows sequence"));
        _groups[5].Properties.Add(new PropertyItemViewModel("Z-Order Group", w.ZOrderGroup ?? "(unavailable)", "Inferred from ExStyle + top-level status"));
        _groups[5].Properties.Add(new PropertyItemViewModel("TopMost Status", w.IsTopMost ? "Yes" : "No", "WS_EX_TOPMOST"));

        // G. Rendering / Composition (spec §9.G)
        _groups[6].Properties.Add(new PropertyItemViewModel("Layered", w.IsLayered.ToString(), "WS_EX_LAYERED"));
        _groups[6].Properties.Add(new PropertyItemViewModel("Transparent (click-through)", w.IsTransparent.ToString(), "WS_EX_TRANSPARENT"));
        _groups[6].Properties.Add(new PropertyItemViewModel("NoRedirBitmap", w.IsNoRedirBitmap.ToString(), "WS_EX_NOREDIRECTIONBITMAP"));

        // H. Diagnostics (spec §9.H)
        _groups[7].Properties.Add(new PropertyItemViewModel("Query Timestamp", w.QueryTimestamp.ToString("HH:mm:ss.fff"), "Snapshot time"));
        _groups[7].Properties.Add(new PropertyItemViewModel("First Observed", w.FirstObserved.ToString("HH:mm:ss"), "Tracking"));
        _groups[7].Properties.Add(new PropertyItemViewModel("Exists", w.Exists.ToString(), "IsWindow"));

        // I. Events
        _groups[8].Properties.Add(new PropertyItemViewModel("Recent Events", "(see Event Log)", "Events tab"));
    }
}


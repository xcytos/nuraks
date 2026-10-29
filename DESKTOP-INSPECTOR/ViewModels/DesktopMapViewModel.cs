using Windows.Foundation;
using CommunityToolkit.Mvvm.ComponentModel;
using NurAks.DesktopInspector.Core.Models;
using System.Collections.ObjectModel;
using System.Windows.Input;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// ViewModel for the Desktop Map (spec §10).
/// Renders a scaled map of monitors with the selected window's rectangle.
/// </summary>
public partial class DesktopMapViewModel : ObservableRecipient, ISupportInitialize
{
    private readonly ObservableCollection<MonitorInfo> _monitors = new();
    public ReadOnlyObservableCollection<MonitorInfo> Monitors { get; }

    [ObservableProperty]
    private double _canvasWidth = 800;

    [ObservableProperty]
    private double _canvasHeight = 600;

    [ObservableProperty]
    private double _scale = 1.0;

    [ObservableProperty]
    private WindowRecord? _selectedWindow;

    [ObservableProperty]
    private Rect? _selectedWindowBounds;

    [ObservableProperty]
    private Rect? _highlightBounds;

    [ObservableProperty]
    private bool _showHighlight;

    [ObservableProperty]
    private bool _highlightEnabled;

    public DesktopMapViewModel()
    {
        Monitors = new ReadOnlyObservableCollection<MonitorInfo>(_monitors);
    }

    public void Initialize(IServiceProvider services) { }

    public void UpdateSnapshot(TopologySnapshot? snapshot)
    {
        _monitors.Clear();
        if (snapshot?.Monitors != null)
        {
            foreach (var m in snapshot.Monitors)
                _monitors.Add(m);
        }
        CalculateScaleAndOffset();
    }

    public void UpdateSelection(WindowRecord? window)
    {
        SelectedWindow = window;
        if (window != null)
        {
            SelectedWindowBounds = new Rect(
                window.WindowRect.Left, window.WindowRect.Top,
                window.Width, window.Height);
        }
        else
        {
            SelectedWindowBounds = null;
        }
    }

    public void ToggleHighlight()
    {
        HighlightEnabled = !HighlightEnabled;
        if (HighlightEnabled)
            HighlightBounds = SelectedWindowBounds;
        else
            HighlightBounds = null;
    }

    private void CalculateScaleAndOffset()
    {
        if (!_monitors.Any()) return;

        var allLeft = _monitors.Min(m => m.MonitorRect.Left);
        var allTop = _monitors.Min(m => m.MonitorRect.Top);
        var allRight = _monitors.Max(m => m.MonitorRect.Right);
        var allBottom = _monitors.Max(m => m.MonitorRect.Bottom);

        double totalWidth = allRight - allLeft;
        double totalHeight = allBottom - allTop;

        CanvasWidth = Math.Max(totalWidth, 400);
        CanvasHeight = Math.Max(totalHeight, 300);
        Scale = Math.Min(CanvasWidth / totalWidth, CanvasHeight / totalHeight) * 0.9;
    }
}


using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using NurAks.DesktopInspector.Core.Enumeration;
using NurAks.DesktopInspector.Core.Models;
using NurAks.DesktopInspector.Core.Snapshots;
using System.Collections.ObjectModel;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// Main window view model per spec §6 and §15: coordinates all child view models,
/// manages refresh cadence, and serves as the central selection hub.
/// </summary>
public partial class MainWindowViewModel : ObservableRecipient
{
    private IServiceProvider _services;

    [ObservableProperty]
    private string _windowTitle = "NurAks Desktop Topology Inspector";

    [ObservableProperty]
    private bool _isLive = true;

    [ObservableProperty]
    private TopologySnapshot? _currentSnapshot;

    [ObservableProperty]
    private WindowRecord? _selectedWindow;

    public TopologyExplorerViewModel TopologyExplorer { get; }
    public PropertyInspectorViewModel PropertyInspector { get; }
    public DesktopMapViewModel DesktopMap { get; }
    public ZOrderExplorerViewModel ZOrderExplorer { get; }
    public WallpaperDiagnosticsViewModel WallpaperDiagnostics { get; }
    public EventLogViewModel EventLog { get; }
    public SettingsViewModel Settings { get; }

    public ObservableCollection<object> AllViewModels { get; } = new();

    public MainWindowViewModel(
        TopologyExplorerViewModel topologyExplorer,
        PropertyInspectorViewModel propertyInspector,
        DesktopMapViewModel desktopMap,
        ZOrderExplorerViewModel zOrderExplorer,
        WallpaperDiagnosticsViewModel wallpaperDiagnostics,
        EventLogViewModel eventLog,
        SettingsViewModel settings)
    {
        TopologyExplorer = topologyExplorer;
        PropertyInspector = propertyInspector;
        DesktopMap = desktopMap;
        ZOrderExplorer = zOrderExplorer;
        WallpaperDiagnostics = wallpaperDiagnostics;
        EventLog = eventLog;
        Settings = settings;

        AllViewModels = new ObservableCollection<object>
        {
            topologyExplorer, propertyInspector, desktopMap,
            zOrderExplorer, wallpaperDiagnostics, eventLog, settings
        };
    }

    public void Initialize(IServiceProvider services)
    {
        _services = services;
        foreach (var vm in AllViewModels.OfType<ISupportInitialize>())
            vm.Initialize(services);

        RefreshCommand.Execute(null);
    }

    [RelayCommand]
    private async Task Refresh()
    {
        var enumerator = new WindowEnumerator();
        var snapshot = await Task.Run(() => enumerator.EnumerateDesktop());
        CurrentSnapshot = snapshot;

        TopologyExplorer.UpdateSnapshot(snapshot, SelectedWindow?.HWND);
        ZOrderExplorer.UpdateSnapshot(snapshot);
        WallpaperDiagnostics.UpdateSnapshot(snapshot);
        EventLog.AddEvent(new TopologyEvent
        {
            Severity = EventSeverity.Info,
            Category = EventCategory.Enumeration,
            Message = $"Refreshed {snapshot.Windows.Count} windows in {snapshot.CollectionDuration.TotalMilliseconds}ms",
            DetailsJson = $"duration_ms={snapshot.CollectionDuration.TotalMilliseconds}"
        });
    }

    [RelayCommand]
    private void TogglePause()
    {
        IsLive = !IsLive;
        if (!IsLive)
            WindowTitle += " — PAUSED";
        else
            WindowTitle = "NurAks Desktop Topology Inspector";
    }

    [RelayCommand]
    private void PickWindow()
    {
        EventLog.AddEvent(new TopologyEvent
        {
            Severity = EventSeverity.Info,
            Category = EventCategory.UI,
            Message = "Pick Window mode activated"
        });
    }

    [RelayCommand]
    private void Highlight()
    {
        if (SelectedWindow != null)
        {
            EventLog.AddEvent(new TopologyEvent
            {
                Severity = EventSeverity.Info,
                Category = EventCategory.UI,
                Message = $"Highlight requested for HWND 0x{(long)SelectedWindow.HWND:X8}",
                TargetHwnd = SelectedWindow.HWND
            });
        }
    }

    [RelayCommand]
    private async Task CaptureSnapshot()
    {
        if (CurrentSnapshot == null) return;

        var manager = new SnapshotManager();
        var path = await Task.Run(() => manager.SaveSnapshotAsync(CurrentSnapshot, "manual-capture"));
        EventLog.AddEvent(new TopologyEvent
        {
            Severity = EventSeverity.Info,
            Category = EventCategory.Snapshot,
            Message = $"Snapshot saved to {path}"
        });
    }

    [RelayCommand]
    private void Export()
    {
        EventLog.AddEvent(new TopologyEvent
        {
            Severity = EventSeverity.Info,
            Category = EventCategory.UI,
            Message = "Export command invoked"
        });
    }

    partial void OnSelectedWindowChanged(WindowRecord? value)
    {
        if (value != null)
        {
            PropertyInspector.UpdateSelection(value);
            DesktopMap.UpdateSelection(value);
            EventLog.AddEvent(new TopologyEvent
            {
                Severity = EventSeverity.Trace,
                Category = EventCategory.Selection,
                Message = $"Selected HWND 0x{(long)value.HWND:X8} ({value.ClassName})",
                TargetHwnd = value.HWND
            });
        }
    }
}



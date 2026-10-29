using CommunityToolkit.Mvvm.ComponentModel;

namespace NurAks.DesktopInspector.UI.ViewModels;

/// <summary>
/// ViewModel for Settings (spec §6.3, §19).
/// Manages refresh cadence, highlight style, logging, and performance settings.
/// </summary>
public partial class SettingsViewModel : ObservableRecipient, ISupportInitialize
{
    [ObservableProperty]
    private int _refreshIntervalMs = 1500;

    [ObservableProperty]
    private bool _autoRefreshEnabled = true;

    [ObservableProperty]
    private string _theme = "Dark";

    [ObservableProperty]
    private string _highlightStyle = "Outline";

    [ObservableProperty]
    private int _highlightDurationSeconds = 5;

    [ObservableProperty]
    private bool _clickThroughHighlight = true;

    [ObservableProperty]
    private bool _reducedMotion = false;

    [ObservableProperty]
    private bool _compactMode = false;

    [ObservableProperty]
    private int _maxEventCount = 1000;

    [ObservableProperty]
    private bool _autoExportEnabled = false;

    [ObservableProperty]
    private string _exportFolder = "";

    [ObservableProperty]
    private bool _redactTitles = false;

    [ObservableProperty]
    private bool _redactProcessPaths = false;

    public SettingsViewModel()
    {
        ExportFolder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NurAks", "DesktopInspector", "Snapshots");
    }

    public void Initialize(IServiceProvider services) { }

    public void Save()
    {
    }
}


using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NurAks.Common.Models;
using NurAks.Core.Config;
using NurAks.EdgeLighting;
using NurAks.Presets;

namespace NurAks.Dashboard.ViewModels;

/// <summary>
/// Main view model for the dashboard.
/// </summary>
public partial class MainViewModel : ViewModelBase
{
    private readonly ConfigManager _configManager;
    private readonly PresetManager _presetManager;
    private readonly EdgeLightingService _edgeLightingService;

    [ObservableProperty]
    private string _currentPage = "Home";

    [ObservableProperty]
    private AppConfig _config;

    [ObservableProperty]
    private PresetConfig? _selectedPreset;

    [ObservableProperty]
    private bool _isEdgeLightingEnabled;

    [ObservableProperty]
    private string _statusMessage = "Ready";

    public MainViewModel()
    {
        _configManager = new ConfigManager();
        _presetManager = new PresetManager();
        _edgeLightingService = new EdgeLightingService();
        _config = new AppConfig();
    }

    public ConfigManager ConfigManager => _configManager;
    public PresetManager PresetManager => _presetManager;
    public EdgeLightingService EdgeLightingService => _edgeLightingService;

    public EdgeConfig TopEdge => Config.EdgeLighting.Top;
    public EdgeConfig BottomEdge => Config.EdgeLighting.Bottom;
    public EdgeConfig LeftEdge => Config.EdgeLighting.Left;
    public EdgeConfig RightEdge => Config.EdgeLighting.Right;

    public IEnumerable<PresetConfig> BuiltInPresets => PresetManager.GetBuiltInPresets();
    public IEnumerable<PresetConfig> CustomPresets => PresetManager.GetCustomPresets();

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        _configManager.Load();
        _presetManager.Initialize();
        Config = _configManager.Config;

        IsEdgeLightingEnabled = Config.EdgeLighting.IsEnabled;
        OnPropertyChanged(nameof(TopEdge));
        OnPropertyChanged(nameof(BottomEdge));
        OnPropertyChanged(nameof(LeftEdge));
        OnPropertyChanged(nameof(RightEdge));
        OnPropertyChanged(nameof(BuiltInPresets));
        OnPropertyChanged(nameof(CustomPresets));

        StatusMessage = $"Loaded {PresetManager.Presets.Count} presets";
    }

    [RelayCommand]
    private void Navigate(string page)
    {
        CurrentPage = page;
    }

    [RelayCommand]
    private void ToggleEdgeLighting()
    {
        Config.EdgeLighting.IsEnabled = IsEdgeLightingEnabled;
        SaveConfig();

        if (IsEdgeLightingEnabled)
            _edgeLightingService.Start();
        else
            _edgeLightingService.Stop();
    }

    [RelayCommand]
    private void ApplyPreset(string presetId)
    {
        var preset = PresetManager.GetPreset(presetId);
        if (preset != null)
        {
            preset.ApplyTo(Config);
            SelectedPreset = preset;
            SaveConfig();
            OnPropertyChanged(nameof(TopEdge));
            OnPropertyChanged(nameof(BottomEdge));
            OnPropertyChanged(nameof(LeftEdge));
            OnPropertyChanged(nameof(RightEdge));
            StatusMessage = $"Applied preset: {preset.Name}";
        }
    }

    [RelayCommand]
    private void SaveCurrentAsPreset()
    {
        var preset = new PresetConfig
        {
            Name = $"Custom {DateTime.Now:HH:mm:ss}",
            EdgeLighting = Config.EdgeLighting
        };
        PresetManager.SavePreset(preset);
        OnPropertyChanged(nameof(CustomPresets));
        StatusMessage = $"Saved preset: {preset.Name}";
    }

    [RelayCommand]
    private void DeletePreset(string presetId)
    {
        if (PresetManager.DeletePreset(presetId))
        {
            OnPropertyChanged(nameof(CustomPresets));
            StatusMessage = "Preset deleted";
        }
    }

    [RelayCommand]
    private void UpdateEdgeColor(string edgeAndColor)
    {
        var parts = edgeAndColor.Split('|');
        if (parts.Length == 4)
        {
            string edge = parts[0];
            if (byte.TryParse(parts[1], out byte r) &&
                byte.TryParse(parts[2], out byte g) &&
                byte.TryParse(parts[3], out byte b))
            {
                var edgeConfig = edge switch
                {
                    "Top" => Config.EdgeLighting.Top,
                    "Bottom" => Config.EdgeLighting.Bottom,
                    "Left" => Config.EdgeLighting.Left,
                    "Right" => Config.EdgeLighting.Right,
                    _ => null
                };

                if (edgeConfig != null)
                {
                    edgeConfig.SetColor(r, g, b);
                    SaveConfig();
                }
            }
        }
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        _configManager.ResetToDefaults();
        Config = _configManager.Config;
        IsEdgeLightingEnabled = Config.EdgeLighting.IsEnabled;
        OnPropertyChanged(nameof(TopEdge));
        OnPropertyChanged(nameof(BottomEdge));
        OnPropertyChanged(nameof(LeftEdge));
        OnPropertyChanged(nameof(RightEdge));
        StatusMessage = "Reset to defaults";
    }

    private void SaveConfig()
    {
        _configManager.Save();
        _edgeLightingService.ApplyConfig(Config);
    }
}

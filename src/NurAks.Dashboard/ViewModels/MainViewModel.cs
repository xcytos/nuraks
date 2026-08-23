using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NurAks.Common;
using NurAks.Common.Effects;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Core;
using NurAks.Core.Config;
using NurAks.Core.Hardware;
using NurAks.EdgeLighting;
using NurAks.Presets;

namespace NurAks.Dashboard.ViewModels;

/// <summary>
/// Main view model for the dashboard.
/// </summary>
public partial class MainViewModel : ViewModelBase
{
    private readonly AppManager _appManager;
    private readonly PresetManager _presetManager;
    private readonly PerformanceMonitor _performanceMonitor;
    private readonly IHardwareThemeObserver _themeObserver;
    private System.Windows.Forms.Timer? _performanceTimer;
    private CancellationTokenSource? _reconnectCts;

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

    [ObservableProperty]
    private string _performanceText = "FPS: -- | RAM: --MB | CPU: --%";

    [ObservableProperty]
    private HardwareThemeData _hardwareTheme = new();

    [ObservableProperty]
    private bool _hardwareConnected;

    [ObservableProperty]
    private string _activePatternId = "";

    [ObservableProperty]
    private ColorEffectType _activeColorEffect = ColorEffectType.Static;

    [ObservableProperty]
    private bool _isColorEffectRunning;

    [ObservableProperty]
    private double _effectSpeed = 1.0;

    [ObservableProperty]
    private byte _effectR = 255;

    [ObservableProperty]
    private byte _effectG = 0;

    [ObservableProperty]
    private byte _effectB = 0;

    [ObservableProperty]
    private string _effectPreviewHex = "#FF0000";

    public MainViewModel()
    {
        _appManager = new AppManager(new EdgeLightingService());
        _presetManager = new PresetManager();
        _performanceMonitor = new PerformanceMonitor();
        _themeObserver = new HardwareThemeClient();
        _config = new AppConfig();
    }

    public ConfigManager ConfigManager => _appManager.ConfigManager;
    public PresetManager PresetManager => _presetManager;
    public IEdgeLightingService EdgeLightingService => _appManager.EdgeLightingService;
    public PerformanceMonitor PerformanceMonitor => _performanceMonitor;

    /// <summary>Available procedural patterns (id, name pairs).</summary>
    public IReadOnlyList<PatternInfo> AvailablePatterns { get; private set; } = Array.Empty<PatternInfo>();

    public event Action<string>? NavigateRequested;

    public EdgeConfig TopEdge => Config.EdgeLighting.Top;
    public EdgeConfig BottomEdge => Config.EdgeLighting.Bottom;
    public EdgeConfig LeftEdge => Config.EdgeLighting.Left;
    public EdgeConfig RightEdge => Config.EdgeLighting.Right;

    public IEnumerable<PresetConfig> BuiltInPresets => PresetManager.GetBuiltInPresets();
    public IEnumerable<PresetConfig> CustomPresets => PresetManager.GetCustomPresets();

    /// <summary>Basic color effects offered on the Color Service page.</summary>
    public IReadOnlyList<ColorEffectType> BasicEffects => ColorEffectEngine.BasicEffects;

    /// <summary>Advanced/showpiece color effects (disco, police, comet, fire, aurora).</summary>
    public IReadOnlyList<ColorEffectType> AdvancedEffects => ColorEffectEngine.AdvancedEffects;

    private ColorEffectRunner? _effectRunner;

    private ColorEffectRunner EffectRunner
    {
        get
        {
            if (_effectRunner == null)
            {
                var observer = _themeObserver;
                _effectRunner = new ColorEffectRunner(async (frame, _) =>
                {
                    await observer.SetColorAsync(frame.R, frame.G, frame.B);
                    if (App.MainWindow != null)
                        App.MainWindow.DispatcherQueue.TryEnqueue(() =>
                            EffectPreviewHex = $"#{frame.R:X2}{frame.G:X2}{frame.B:X2}");
                });
            }
            return _effectRunner;
        }
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();

        StartupHelper.EnsureDirectories();
        _presetManager.Initialize();
        await _appManager.InitializeAsync();
        Config = ConfigManager.Config;

        IsEdgeLightingEnabled = Config.EdgeLighting.IsEnabled;
        OnPropertyChanged(nameof(TopEdge));
        OnPropertyChanged(nameof(BottomEdge));
        OnPropertyChanged(nameof(LeftEdge));
        OnPropertyChanged(nameof(RightEdge));
        OnPropertyChanged(nameof(BuiltInPresets));
        OnPropertyChanged(nameof(CustomPresets));

        _themeObserver.ThemeChanged += OnThemeChanged;
        _themeObserver.ConnectionChanged += OnThemeConnectionChanged;
        _ = ConnectHardwareThemeAsync();

        AvailablePatterns = EdgeLightingService.GetAvailablePatterns();
        SetActivePattern("particle-wave");

        _performanceMonitor.Start();
        _performanceTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _performanceTimer.Tick += (s, e) =>
        {
            _performanceMonitor.Update();
            PerformanceText = _performanceMonitor.GetSummary();
        };
        _performanceTimer.Start();

        StatusMessage = $"Loaded {PresetManager.Presets.Count} presets";
    }

    /// <summary>Connect to the hardware theme runtime. Fails silently; perception is additive.</summary>
    private async Task ConnectHardwareThemeAsync()
    {
        await _themeObserver.ConnectAsync();
        if (!_themeObserver.IsConnected)
            StartReconnectLoop();
    }

    private void StartReconnectLoop()
    {
        if (_reconnectCts != null) return;
        _reconnectCts = new CancellationTokenSource();
        _ = ReconnectLoopAsync(_reconnectCts.Token);
    }

    private void StopReconnectLoop()
    {
        _reconnectCts?.Cancel();
        _reconnectCts?.Dispose();
        _reconnectCts = null;
    }

    private async Task ReconnectLoopAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(5), token);
                if (_themeObserver.IsConnected)
                {
                    StopReconnectLoop();
                    return;
                }
                await _themeObserver.ConnectAsync();
                if (_themeObserver.IsConnected)
                {
                    StopReconnectLoop();
                    return;
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    private void OnThemeChanged(HardwareThemeData theme)
    {
        EdgeLightingService.ApplyHardwareTheme(theme);
        if (App.MainWindow != null)
            App.MainWindow.DispatcherQueue.TryEnqueue(() => HardwareTheme = theme);
    }

    private void OnThemeConnectionChanged(bool connected)
    {
        if (!connected)
        {
            EdgeLightingService.ApplyHardwareTheme(null);
            StartReconnectLoop();
            StopColorEffectInternal();
        }
        else
        {
            StopReconnectLoop();
        }

        if (App.MainWindow != null)
            App.MainWindow.DispatcherQueue.TryEnqueue(() =>
            {
                HardwareConnected = connected;
                if (!connected)
                    HardwareTheme = new HardwareThemeData();
            });
    }

    [RelayCommand]
    private void Navigate(string page)
    {
        CurrentPage = page;
        NavigateRequested?.Invoke(page);
    }

    [RelayCommand]
    private void ToggleEdgeLighting()
    {
        if (IsEdgeLightingEnabled)
            _appManager.StopEdgeLighting();
        else
            _appManager.StartEdgeLighting();

        Config = ConfigManager.Config;
        IsEdgeLightingEnabled = Config.EdgeLighting.IsEnabled;
    }

    /// <summary>Starts (or live-updates) the selected color effect on the keyboard.</summary>
    [RelayCommand]
    private void StartColorEffect()
    {
        EffectRunner.Update(ActiveColorEffect, EffectR, EffectG, EffectB, EffectSpeed);
        if (!IsColorEffectRunning)
        {
            EffectRunner.Start(ActiveColorEffect, EffectR, EffectG, EffectB, EffectSpeed);
            IsColorEffectRunning = true;
        }
        StatusMessage = $"Effect: {ColorEffectEngine.DisplayName(ActiveColorEffect)}";
    }

    /// <summary>Stops the running color effect.</summary>
    [RelayCommand]
    private void StopColorEffect() => StopColorEffectInternal();

    private void StopColorEffectInternal()
    {
        if (_effectRunner == null) return;
        _effectRunner.StopAsync().GetAwaiter().GetResult();
        IsColorEffectRunning = false;
    }

    /// <summary>Queries the hardware service health endpoint; null when unreachable.</summary>
    public Task<string?> HardwareHealthCheckAsync() => _themeObserver.HealthCheckAsync();

    /// <summary>Start edge lighting explicitly.</summary>
    public void StartEdgeLighting()
    {
        _appManager.StartEdgeLighting();
        Config = ConfigManager.Config;
        IsEdgeLightingEnabled = Config.EdgeLighting.IsEnabled;
    }

    /// <summary>Stop edge lighting explicitly.</summary>
    public void StopEdgeLighting()
    {
        _appManager.StopEdgeLighting();
        Config = ConfigManager.Config;
        IsEdgeLightingEnabled = Config.EdgeLighting.IsEnabled;
    }

    /// <summary>Save and apply configuration changes to the running service.</summary>
    public void ApplyConfig()
    {
        _appManager.ApplyConfig();
    }

    /// <summary>Switch the active procedural pattern (empty = manual mode).</summary>
    public void SetActivePattern(string? patternId)
    {
        SaveActivePatternPreset();

        ActivePatternId = patternId ?? "";
        EdgeLightingService.SetActivePattern(string.IsNullOrEmpty(ActivePatternId) ? null : ActivePatternId);

        if (!string.IsNullOrEmpty(ActivePatternId))
        {
            if (!Config.EdgeLighting.PatternPresets.TryGetValue(ActivePatternId, out var preset))
            {
                preset = new PatternPreset { Thickness = 8, Falloff = 40 };
                Config.EdgeLighting.PatternPresets[ActivePatternId] = preset;
            }
            ApplyPresetToEdges(preset);
            ApplyConfig();
        }
        else if (Config.EdgeLighting.PatternPresets.TryGetValue("manual", out var manPreset))
        {
            ApplyPresetToEdges(manPreset);
            ApplyConfig();
        }
    }

    /// <summary>Persist current edge values to the active pattern's preset (or "manual" key).</summary>
    public void SaveActivePatternPreset()
    {
        string key = string.IsNullOrEmpty(ActivePatternId) ? "manual" : ActivePatternId;
        var presets = Config.EdgeLighting.PatternPresets;
        if (!presets.ContainsKey(key))
            presets[key] = new PatternPreset();

        var p = presets[key];
        var first = Config.EdgeLighting.Top;
        p.Thickness = first.Thickness;
        p.Opacity = first.Opacity;
        p.Falloff = first.Falloff;
        p.Softness = first.Softness;
        p.BlurRadius = first.BlurRadius;
    }

    private void ApplyPresetToEdges(PatternPreset preset)
    {
        foreach (var edge in new[] { Config.EdgeLighting.Top, Config.EdgeLighting.Bottom, Config.EdgeLighting.Left, Config.EdgeLighting.Right })
        {
            edge.Thickness = preset.Thickness;
            edge.Opacity = preset.Opacity;
            edge.Falloff = preset.Falloff;
            edge.Softness = preset.Softness;
            edge.BlurRadius = preset.BlurRadius;
        }
    }

    /// <summary>Add a new gradient to the library and apply.</summary>
    public GradientConfig AddGradient(string name)
    {
        var gradient = new GradientConfig
        {
            Name = name,
            Stops = new List<GradientStop>
            {
                new() { Red = 255, Green = 0, Blue = 0, Offset = 0f },
                new() { Red = 0, Green = 0, Blue = 255, Offset = 1f }
            }
        };
        Config.EdgeLighting.Gradients.Add(gradient);
        ApplyConfig();
        return gradient;
    }

    /// <summary>Remove a gradient from the library and clear edges referencing it.</summary>
    public void RemoveGradient(string gradientId)
    {
        var gradient = Config.EdgeLighting.Gradients.FirstOrDefault(g => g.Id == gradientId);
        if (gradient == null) return;

        Config.EdgeLighting.Gradients.Remove(gradient);
        foreach (var edge in new[] { Config.EdgeLighting.Top, Config.EdgeLighting.Bottom, Config.EdgeLighting.Left, Config.EdgeLighting.Right })
        {
            if (edge.GradientId == gradientId)
                edge.GradientId = string.Empty;
        }
        ApplyConfig();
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
        ConfigManager.ResetToDefaults();
        Config = ConfigManager.Config;
        IsEdgeLightingEnabled = Config.EdgeLighting.IsEnabled;
        OnPropertyChanged(nameof(TopEdge));
        OnPropertyChanged(nameof(BottomEdge));
        OnPropertyChanged(nameof(LeftEdge));
        OnPropertyChanged(nameof(RightEdge));
        StatusMessage = "Reset to defaults";
    }

    private void SaveConfig()
    {
        _appManager.ApplyConfig();
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Core;
using NurAks.Wallpaper;
using System.Linq;
using System.Numerics;
using Windows.UI;

namespace NurAks.Dashboard.ViewModels;

/// <summary>
/// View model for the Wallpaper browser page.
/// Evidence: MainViewModel.cs:18 — extends ViewModelBase (which extends ObservableObject)
/// Evidence: rules.md:103-104 — ObservableProperty + RelayCommand conventions
/// Evidence: MainViewModel.cs:77 — MainViewModel creates EdgeLightingService via AppManager
/// </summary>
public partial class WallpaperViewModel : ViewModelBase
{
    private readonly IWallpaperEngine _engine;
    private WallpaperConfig _config;
    private readonly IHardwareThemeObserver _themeObserver;
    private readonly DispatcherQueue? _dispatcher;
    private bool _engineInitialized;
    private bool _hardwareInitStarted;

    // Phase B M1: Runtime IPC client (connect-on-start, 500ms budget; no-op when
    // NurAks.Runtime is not running — the local engine path is unchanged until M3).
    private readonly RuntimePipeClient _runtime = new();

    [ObservableProperty]
    private bool _isWallpaperEnabled;

    [ObservableProperty]
    private int _opacity = 100;

    [ObservableProperty]
    private int _intensity = 100;

    [ObservableProperty]
    private RgbMode _rgbMode = RgbMode.Accent;

    [ObservableProperty]
    private WallpaperQuality _quality = WallpaperQuality.High;

    [ObservableProperty]
    private int _targetFps = 60;

    [ObservableProperty]
    private bool _multiMonitorIndependent;

    [ObservableProperty]
    private WallpaperRenderMode _renderMode = WallpaperRenderMode.Overlay;

    [ObservableProperty]
    private WallpaperGovernorMode _governorMode = WallpaperGovernorMode.Auto;

    [ObservableProperty]
    private string _selectedPatternId = "";

    [ObservableProperty]
    private double _currentFps;

    [ObservableProperty]
    private Windows.UI.Color _backgroundColor = Windows.UI.Color.FromArgb(255, 0, 0, 0);

    public IReadOnlyList<WallpaperPatternInfo> AvailablePatterns { get; private set; } = Array.Empty<WallpaperPatternInfo>();

    /// <summary>
    /// Phase C status strip text, e.g. "Auto/Legacy 0.5x/15fps cpu=12%".
    /// Read from the engine's AdaptiveGovernor (WallpaperEngine, not the interface).
    /// </summary>
    public string GovernorStatus => (_engine as WallpaperEngine)?.GovernorStatus ?? "--";

    public WallpaperConfig Config => _config;
    public bool HardwareConnected { get; private set; }
    public HardwareThemeData HardwareTheme { get; private set; } = new();

    public WallpaperViewModel()
    {
        _engine = new WallpaperEngine();
        _config = new WallpaperConfig();
        _themeObserver = new Core.Hardware.HardwareThemeClient();
        _dispatcher = DispatcherQueue.GetForCurrentThread();
    }

    public WallpaperViewModel(IWallpaperEngine engine, IHardwareThemeObserver themeObserver)
    {
        _engine = engine;
        _config = new WallpaperConfig();
        _themeObserver = themeObserver;
        _dispatcher = DispatcherQueue.GetForCurrentThread();
    }

    public override Task InitializeAsync()
    {
        DebugLog.Log("[DEBUG] WallpaperViewModel: InitializeAsync START");
        try
        {
            // Fast: set available patterns immediately (synchronous, before any blocking).
            AvailablePatterns = _engine.GetAvailablePatterns();
            DebugLog.Log($"[DEBUG] WallpaperViewModel: {AvailablePatterns.Count} patterns available");

            // Subscribe to events BEFORE connecting — ConnectAsync fires ConnectionChanged
            // synchronously on success/failure, so we must be listening first.
            _themeObserver.ThemeChanged += OnThemeChanged;
            _themeObserver.ConnectionChanged += OnConnectionChanged;

            // Phase B M1: connect-on-start to the Runtime pipe (500ms budget,
            // fire-and-forget — a missing Runtime is a silent no-op, never blocks UI).
            _ = Task.Run(async () =>
            {
                try { await _runtime.ConnectAsync(); }
                catch (Exception ex)
                {
                    DebugLog.Log($"[RuntimeClient] connect failed: {ex.GetType().Name}: {ex.Message}");
                }
            });

            // Start hardware connection in background (non-blocking). ConnectAsync has a
            // 5-second timeout and will complete on its own; the UI is not blocked.
            if (!_hardwareInitStarted)
            {
                _hardwareInitStarted = true;
                _ = Task.Run(async () =>
                {
                    try
                    {
                        DebugLog.Log("[DEBUG] WallpaperViewModel: connecting to theme observer (background)...");
                        await _themeObserver.ConnectAsync();
                        DebugLog.Log($"[DEBUG] WallpaperViewModel: theme observer connected = {_themeObserver.IsConnected}");
                    }
                    catch (Exception ex)
                    {
                        DebugLog.Log($"[ERROR] WallpaperViewModel: background hardware init failed: {ex.GetType().Name}: {ex.Message}");
                    }
                });
            }

            DebugLog.Log("[DEBUG] WallpaperViewModel: InitializeAsync DONE (hardware connecting in background)");
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[ERROR] WallpaperViewModel: InitializeAsync FAILED: {ex.GetType().Name}: {ex.Message}");
            DebugLog.Log($"[ERROR] WallpaperViewModel: StackTrace: {ex.StackTrace}");
            throw;
        }

        return Task.CompletedTask;
    }

    private void OnThemeChanged(HardwareThemeData theme)
    {
        if (_dispatcher?.HasThreadAccess == true)
            ApplyThemeUpdate(theme);
        else if (_dispatcher != null)
            _dispatcher.TryEnqueue(() => ApplyThemeUpdate(theme));
        else
            ApplyThemeUpdate(theme);
    }

    private void ApplyThemeUpdate(HardwareThemeData theme)
    {
        HardwareTheme = theme;
        OnPropertyChanged(nameof(HardwareConnected));
        _config.HardwareAccent = new Vector3(theme.R / 255f, theme.G / 255f, theme.B / 255f);
    }

    private void OnConnectionChanged(bool connected)
    {
        if (_dispatcher?.HasThreadAccess == true)
            ApplyConnectionUpdate(connected);
        else if (_dispatcher != null)
            _dispatcher.TryEnqueue(() => ApplyConnectionUpdate(connected));
        else
            ApplyConnectionUpdate(connected);
    }

    private void ApplyConnectionUpdate(bool connected)
    {
        HardwareConnected = connected;
        OnPropertyChanged(nameof(HardwareConnected));
    }

    [RelayCommand]
    private async Task ApplyWallpaperConfig()
    {
        // Create a NEW config object (not modify _config in-place) so the engine can
        // detect RenderMode transitions by comparing old vs new mode.
        // Evidence: GA017-CP011 — in-place modification caused _controller.Config to
        // already reflect new RenderMode before engine's ApplyConfig could snapshot it.
        var config = new WallpaperConfig
        {
            IsEnabled = IsWallpaperEnabled,
            Opacity = Opacity,
            Intensity = Intensity,
            RgbMode = RgbMode,
            Quality = Quality,
            TargetFps = TargetFps,
            MultiMonitorIndependent = MultiMonitorIndependent,
            RenderMode = RenderMode,
            GovernorMode = GovernorMode, // Phase C: Adaptive Glass mode
            PatternId = SelectedPatternId,
            BackgroundColor = new Vector3(
                BackgroundColor.R / 255f,
                BackgroundColor.G / 255f,
                BackgroundColor.B / 255f),
            HardwareAccent = _config.HardwareAccent,
            RgbPhaseSpeed = _config.RgbPhaseSpeed,
            Version = _config.Version,
            PatternParams = _config.PatternParams
        };
        _config = config;

        _engine.ApplyConfig(_config);
        OnPropertyChanged(nameof(GovernorStatus)); // Phase C: refresh status strip (tier/mode)

        // Phase B M1: apply → IPC push (best-effort; Runtime absent = no-op).
        _ = _runtime.PushApplyAsync(config);

        if (IsWallpaperEnabled)
        {
            StatusMessage = "Starting wallpaper engine...";
            await EnsureEngineInitializedAsync();
            if (!_engineInitialized) return;
            _engine.Start();
            StatusMessage = $"Wallpaper running — {_engine.ScreenWidth}x{_engine.ScreenHeight}";
        }
        else
        {
            _engine.Stop();
            StatusMessage = "Wallpaper stopped";
        }
    }

    private async Task EnsureEngineInitializedAsync()
    {
        if (_engineInitialized) return;
        try
        {
            var monitors = new MonitorManager();
            monitors.Refresh();
            var handles = monitors.Monitors.Select(m => m.Handle).ToArray();
            var primary = monitors.PrimaryMonitor;
            var width = primary?.Width ?? 1920;
            var height = primary?.Height ?? 1080;

            await _engine.InitializeAsync(width, height, handles);
            _engineInitialized = true;
        }
        catch (Exception ex)
        {
            StatusMessage = $"Wallpaper engine init failed: {ex.Message}";
            DebugLog.Log($"[ERROR] WallpaperViewModel: EnsureEngineInitializedAsync failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    [RelayCommand]
    private void SelectPattern(string patternId)
    {
        SelectedPatternId = patternId;
        if (_config.PatternId != patternId)
        {
            _config.PatternId = patternId;
        }

        // Only push to the engine if it's already initialized and running.
        // If the engine is not running, the pattern will be applied when
        // ApplyWallpaperConfig is called. This avoids race conditions where
        // the render loop reads a pattern mid-update.
        if (_engineInitialized && _engine.IsRunning)
        {
            _engine.SetActivePattern(patternId);
            _engine.ApplyConfig(_config);
        }
        else
        {
            _engine.SetActivePattern(patternId);
        }

        // Phase B M1: preview → preview IPC (pattern selection drives the preview).
        _ = _runtime.PushPreviewAsync(patternId, _config.PatternParams);
        DebugLog.Log($"[DEBUG] SelectPattern: active pattern = {patternId}, engineRunning={_engine.IsRunning}");
    }

    [RelayCommand]
    private void ToggleWallpaper()
    {
        IsWallpaperEnabled = !IsWallpaperEnabled;
        if (IsWallpaperEnabled)
        {
            StatusMessage = "Wallpaper enabled — click 'Apply Wallpaper' or it will auto-start";
        }
        else
        {
            // Immediately stop the wallpaper engine so the overlay is hidden.
            // Without this, the overlay stays visible until ApplyWallpaperConfig is called.
            if (_engine.IsRunning)
            {
                _engine.Stop();
                StatusMessage = "Wallpaper stopped";
                OnPropertyChanged(nameof(CurrentFps));
            }
            else
            {
                StatusMessage = "Wallpaper disabled";
            }
        }
    }

    [RelayCommand]
    private void NavigateToEditor(string patternId)
    {
        NavigateRequested?.Invoke($"Editor:{patternId}");
    }

    [RelayCommand]
    private void OpenEditor()
    {
        if (!string.IsNullOrEmpty(SelectedPatternId))
            NavigateRequested?.Invoke($"Editor:{SelectedPatternId}");
    }

    public event Action<string>? NavigateRequested;

    public WallpaperPatternInfo? GetPattern(string id) =>
        AvailablePatterns.FirstOrDefault(p => p.Id == id);

    /// <summary>Render one preview frame of the active pattern at the requested size (BGRA8 bytes).</summary>
    public byte[]? RenderPreview(int width, int height) => _engine.RenderPreviewFrame(width, height);
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Dispatching;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Core;
using NurAks.Wallpaper;
using System.Collections.ObjectModel;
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

    /// <summary>Static image wallpaper: the picture picked on the page, set as the desktop background.</summary>
    [ObservableProperty]
    private string? _imagePath = ImageState.Path;

    /// <summary>
    /// Header switch: false = Live pattern engine, true = Static picture.
    /// Decides what "Apply Wallpaper" does — see ApplyWallpaperConfig.
    /// </summary>
    [ObservableProperty]
    private bool _staticMode = ImageState.Static;

    // =====================================================================
    //  §1 framing state — RESOLUTION-INDEPENDENT by contract. Pan is normalised
    //  to [-1,1], zoom is a unit multiplier and rotation is degrees, so nothing
    //  here is tied to a canvas size and the preview and baker cannot drift apart.
    //  Pixel offsets are never stored and never passed to the backend.
    // =====================================================================
    [ObservableProperty] private WallpaperFitMode _fitMode = WallpaperFitMode.Fill;
    [ObservableProperty] private double _zoom = 1.0;
    [ObservableProperty] private double _panX;
    [ObservableProperty] private double _panY;
    [ObservableProperty] private int _rotation;
    [ObservableProperty] private bool _flipH;
    [ObservableProperty] private int _blurStrength = 35;
    [ObservableProperty] private double _blurDim = 0.25;
    [ObservableProperty] private string _targetMonitorId = WallpaperFraming.MonitorAll;

    /// <summary>§5 Revert is enabled from the moment an apply succeeds.</summary>
    [ObservableProperty] private bool _canRevert;

    /// <summary>Last bake telemetry, e.g. "baked 1920x1080 in 142 ms".</summary>
    [ObservableProperty] private string _bakeStatus = string.Empty;

    /// <summary>§4.1 monitors in physical pixels; the preview locks its aspect to the selected one.</summary>
    public ObservableCollection<DesktopMonitor> Monitors { get; } = new();

    [ObservableProperty] private DesktopMonitor? _selectedMonitor;

    /// <summary>§4.2 desktop state captured immediately before the last apply.</summary>
    private WallpaperSnapshot? _lastSnapshot;

    // Persisted: without this a restart clears ImagePath, the preview guard stops matching and
    // the page silently falls back to showing the last live pattern in Static mode.
    private static readonly (string? Path, bool Static) ImageState = LoadImageState();

    private static readonly string ImageStatePath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NurAks", "image-wallpaper.json");

    private static (string? Path, bool Static) LoadImageState()
    {
        try
        {
            if (System.IO.File.Exists(ImageStatePath))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(ImageStatePath));
                var root = doc.RootElement;
                string? path = root.TryGetProperty("imagePath", out var p) ? p.GetString() : null;
                bool stat = root.TryGetProperty("staticMode", out var s) && s.GetBoolean();
                if (path != null && !System.IO.File.Exists(path)) path = null;
                return (path, stat);
            }
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "LoadImageState");
        }
        return (null, false);
    }

    private void SaveImageState()
    {
        try
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ImageStatePath)!);
            System.IO.File.WriteAllText(ImageStatePath,
                System.Text.Json.JsonSerializer.Serialize(new { imagePath = ImagePath, staticMode = StaticMode }));
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "SaveImageState");
        }
    }

    partial void OnImagePathChanged(string? value) => SaveImageState();
    partial void OnStaticModeChanged(bool value) => SaveImageState();

    /// <summary>Last 10 wallpapers used as a static image, most recent first, persisted.</summary>
    public ObservableCollection<string> RecentImages { get; } = LoadRecents();

    private const int MaxRecentImages = 10;

    private static readonly string RecentImagesPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NurAks", "recent-images.json");

    private static ObservableCollection<string> LoadRecents()
    {
        try
        {
            if (System.IO.File.Exists(RecentImagesPath))
            {
                var json = System.IO.File.ReadAllText(RecentImagesPath);
                var list = System.Text.Json.JsonSerializer.Deserialize<List<string>>(json);
                if (list != null) return new ObservableCollection<string>(list);
            }
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "LoadRecents");
        }
        return new ObservableCollection<string>();
    }

    /// <summary>Records a picture in the last-10 list (deduped, newest first, pruned).</summary>
    private void AddRecent(string path)
    {
        try
        {
            RecentImages.Remove(path);
            RecentImages.Insert(0, path);

            for (int i = RecentImages.Count - 1; i >= 0; i--)
            {
                if (!System.IO.File.Exists(RecentImages[i])) RecentImages.RemoveAt(i);
            }
            while (RecentImages.Count > MaxRecentImages)
            {
                RecentImages.RemoveAt(RecentImages.Count - 1);
            }

            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(RecentImagesPath)!);
            System.IO.File.WriteAllText(RecentImagesPath,
                System.Text.Json.JsonSerializer.Serialize(RecentImages.ToList()));
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "AddRecent");
        }
    }

    /// <summary>
    /// Pick-result handler: STAGES the picture and flips the page to Static mode. The wallpaper
    /// itself is only written when the user presses Apply Wallpaper, so the flow is exactly
    /// "switch to Static -> choose a picture -> Apply".
    /// </summary>
    [RelayCommand]
    private async Task<bool> SetImageAsync(string path)
    {
        try
        {
            if (!System.IO.File.Exists(path))
            {
                StatusMessage = "That file no longer exists";
                return false;
            }

            ImagePath = path;
            StaticMode = true; // picking a picture means you want the static wallpaper
            AddRecent(path);
            StatusMessage = $"Selected {System.IO.Path.GetFileName(path)} — press Apply Wallpaper to set it";
            await Task.CompletedTask;
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "SetImage");
            StatusMessage = $"Image failed: {ex.Message}";
            return false;
        }
    }

    [RelayCommand]
    private void ClearImage()
    {
        if (_engine is not WallpaperEngine engine) return;
        engine.ClearStaticImage();
        ImagePath = null;
        StatusMessage = "Original background restored";
    }

    /// <summary>§1 snapshot the current UI framing into the shared, clamped contract.</summary>
    public WallpaperFraming BuildFraming() => new WallpaperFraming
    {
        SourcePath = ImagePath ?? string.Empty,
        TargetMonitorId = TargetMonitorId,
        FitMode = FitMode,
        Zoom = Zoom,
        PanX = PanX,
        PanY = PanY,
        Rotation = Rotation,
        FlipH = FlipH,
        BgColor = $"#{BackgroundColor.R:X2}{BackgroundColor.G:X2}{BackgroundColor.B:X2}",
        BlurStrength = BlurStrength,
        BlurDim = BlurDim,
    };

    /// <summary>
    /// §4.1 pull the real monitor sizes. GetMonitorsAsync initialises the desktop service on
    /// demand, so this works without forcing RenderMode=Desktop (which would start the live
    /// engine just to measure a screen).
    /// </summary>
    public async Task LoadMonitorsAsync()
    {
        if (_engine is not WallpaperEngine engine) return;
        try
        {
            var list = await engine.GetMonitorsAsync();
            Monitors.Clear();
            foreach (var m in list) Monitors.Add(m);
            if (SelectedMonitor is null && Monitors.Count > 0) SelectedMonitor = Monitors[0];
            if (SelectedMonitor is not null)
                TargetMonitorId = string.IsNullOrEmpty(SelectedMonitor.MonitorID)
                    ? WallpaperFraming.MonitorAll
                    : SelectedMonitor.MonitorID;
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "LoadMonitors");
        }
    }

    /// <summary>
    /// Capability contract shown in the status strip: is the live wallpaper provably behind
    /// the desktop icons? Refreshed after every apply so the user can SEE a shell change
    /// (for example after a Windows update reorganises Progman/WorkerW).
    /// </summary>
    public string LayerStatus => (_engine as WallpaperEngine)?.LayerStatus ?? "—";

    /// <summary>The picture Windows currently shows, if it resolves to a real image file.</summary>
    public async Task<string?> GetCurrentWallpaperAsync()
    {
        if (_engine is not WallpaperEngine engine) return null;
        return await engine.GetCurrentWallpaperPathAsync();
    }

    /// <summary>
    /// Puts an existing picture (typically the desktop's current background) into the last-10
    /// strip WITHOUT staging it — showing it in Recents must not change the preview or the
    /// mode. AddRecent prunes missing files and dedupes, so this is idempotent.
    /// </summary>
    public void SurfaceRecent(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !System.IO.File.Exists(path)) return;
        AddRecent(path);
    }

    /// <summary>§5 Revert button — one click back to the desktop as it was before the apply.</summary>
    [RelayCommand]
    private async Task RevertWallpaperAsync()
    {
        if (_engine is not WallpaperEngine engine)
        {
            StatusMessage = "Wallpaper engine unavailable";
            return;
        }

        bool ok = await engine.RevertWallpaperAsync(_lastSnapshot);
        StatusMessage = ok ? "Reverted to the previous wallpaper" : "Nothing to revert yet";
        if (ok) CanRevert = false;
    }

    /// <summary>
    /// §3+§4 static Apply: BAKE the framing into exact monitor pixels, then hand the PNG to
    /// IDesktopWallpaper. Windows never has to interpret pan/zoom/rotation itself — the only
    /// way those survive — and the file is a uniquely named lossless PNG, so the shell cannot
    /// skip the refresh by caching on the path (§6).
    /// </summary>
    private async Task ApplyStaticImageAsync()
    {
        try
        {
            if (_engine is not WallpaperEngine engine)
            {
                StatusMessage = "Wallpaper engine unavailable";
                return;
            }

            if (string.IsNullOrEmpty(ImagePath) || !System.IO.File.Exists(ImagePath))
            {
                StatusMessage = "Choose an image first - press Choose image...";
                return;
            }

            // A live engine and a static picture compete for the same desktop surface.
            if (engine.IsRunning)
            {
                engine.Stop();
                IsWallpaperEnabled = false;
                DebugLog.Log("[WallpaperViewModel] live engine stopped to show the static image");
            }

            var framing = BuildFraming();

            var monitors = await engine.GetMonitorsAsync();
            var target = monitors.FirstOrDefault(m => m.MonitorID == TargetMonitorId) ?? monitors.FirstOrDefault();
            if (target is null || target.Width <= 0 || target.Height <= 0)
            {
                StatusMessage = "No monitor with a usable size was detected";
                return;
            }

            int index = 0;
            for (int i = 0; i < monitors.Count; i++)
                if (ReferenceEquals(monitors[i], target)) { index = i; break; }

            // §4.2 capture the CURRENT desktop first, so Revert restores exactly what the
            // user had — not what the app happened to see at startup.
            var snapshot = await engine.TakeWallpaperSnapshotAsync();
            if (snapshot is { IsValid: true })
            {
                _lastSnapshot = snapshot;
                CanRevert = true;
            }

            BakeResult bake;
            try
            {
                bake = await WallpaperBaker.BakeAsync(
                    framing, target.Width, target.Height, index,
                    string.IsNullOrEmpty(target.MonitorID) ? WallpaperFraming.MonitorAll : target.MonitorID);
            }
            catch (Exception bakeEx)
            {
                DebugLog.LogError(bakeEx, "BakeStaticImage");
                StatusMessage = $"Bake failed: {bakeEx.Message}";
                return;
            }

            bool ok = await engine.SetBakedWallpaperAsync(bake.Path, framing.TargetMonitorId);
            if (ok) AddRecent(ImagePath);

            BakeStatus = ok
                ? $"baked {bake.Width}x{bake.Height} in {bake.ElapsedMs} ms"
                : "baked, but the shell did not confirm the new path";

            StatusMessage = ok
                ? $"Wallpaper applied — {System.IO.Path.GetFileName(ImagePath)} ({FitMode})"
                : "Could not apply that image (the shell refused it)";
            OnPropertyChanged(nameof(GovernorStatus));
            OnPropertyChanged(nameof(LayerStatus));
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "ApplyStaticImage");
            StatusMessage = $"Image failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ApplyWallpaperConfig()
    {
        // Static mode: Apply means "write the picture I picked as the Windows wallpaper".
        if (StaticMode)
        {
            await ApplyStaticImageAsync();
            return;
        }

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

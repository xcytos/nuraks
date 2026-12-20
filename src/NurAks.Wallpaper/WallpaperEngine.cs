using Microsoft.Graphics.Canvas;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Color = Windows.UI.Color;

namespace NurAks.Wallpaper;

/// <summary>
/// Full-screen wallpaper engine. Manages the render loop with drift-compensating
/// timing (replacing the Thread.Sleep(16) pattern that GA017-CP004 identified
/// as "always sub-60fps"), multi-monitor overlay support, and live config updates.
///
/// Supports two render modes:
/// - Overlay: floating HWND layered window (transparent, click-through)
/// - Desktop: real Windows desktop wallpaper via IDesktopWallpaper COM API
///
/// Evidence: EdgeLightingService.cs:196 RenderLoop pattern (Thread.Sleep(16))
/// Evidence: GA017-CP004 learned memory: "WndProc delegate must be class-level field"
/// Evidence: GA017-CP004 learned memory: "Thread.Sleep(16) without compensation = always sub-60fps"
/// Evidence: EdgeLightingService.cs:56 lock(_syncRoot) for thread-safe config updates
/// </summary>
public class WallpaperEngine : IWallpaperEngine, IDisposable
{
    private readonly WallpaperRenderer _renderer;
    private readonly WallpaperController _controller;
    private readonly WallpaperOverlay _overlay;
    private readonly Stopwatch _frameStopwatch = new();
    private readonly object _syncRoot = new();

    private CanvasDevice? _device;
    private Thread? _renderThread;
    private DateTime _lastFrameTime;
    private float _accumulatedTime;
    private volatile bool _isRunning;
    private volatile bool _loopActive;
    private int _screenWidth;
    private int _screenHeight;
    private double _currentFps;
    private int _frameCount;
    private readonly Stopwatch _fpsTimer = new();
    private double _lastFpsUpdate;
    private bool _disposed;
    private CanvasRenderTarget? _previewTarget;
    private int _previewW;
    private int _previewH;
    private readonly Stopwatch _previewClock = Stopwatch.StartNew();

    // Desktop wallpaper mode fields
    private DesktopWallpaperService? _desktopWallpaper;
    private List<DesktopMonitor>? _desktopMonitors;
    private CanvasRenderTarget? _desktopTarget;
    private SwapChainDesktopRenderer? _swapChainRenderer;
    private int _desktopW;
    private int _desktopH;
    private int _frameCounter;
    private const int DesktopFrameSkip = 3; // Update wallpaper every 3 frames (~20 FPS at 60fps render loop)

    // Phase A — Self-Healing Reliability Layer (spec 20658dd9)
    private SelfHealingSupervisor? _healer;
    private volatile bool _primeFrame0;   // A5: present frame 0 immediately (start/unlock/resume)

    // Phase C — Adaptive Glass governor (spec 718bd008)
    private readonly AdaptiveGovernor _governor = new();

    // Evidence: GA017-CP004: "WndProc delegate must be class-level field to survive GC"
    // WndProc is stored as a field on WallpaperOverlay, not a local delegate.

    public bool IsRunning => _isRunning;
    public int ScreenWidth => _screenWidth;
    public int ScreenHeight => _screenHeight;
    public double CurrentFps => _currentFps;

    public WallpaperEngine()
    {
        _renderer = new WallpaperRenderer();
        _controller = new WallpaperController();
        _overlay = new WallpaperOverlay();
    }

    public async Task InitializeAsync(int screenWidth, int screenHeight, IEnumerable<IntPtr> displayHandles)
    {
        _screenWidth = screenWidth;
        _screenHeight = screenHeight;

        _device = CanvasDevice.GetSharedDevice();
        _renderer.EnsureRenderTarget(_device, screenWidth, screenHeight);

        // Pre-load all pattern shaders into cache to avoid blocking on first render
        // Evidence: GA017-CP004 — first RenderFrame blocks on synchronous .cso resource read
        _renderer.PreloadShaders(_controller.GetAllPatterns());

        await _overlay.InitializeAsync(screenWidth, screenHeight, displayHandles);

        // Pre-initialize desktop wallpaper service if desktop mode is selected.
        // This avoids blocking in Start() with GetAwaiter().GetResult().
        // Evidence: DesktopWallpaperService.cs:65 — InitializeAsync creates COM IDesktopWallpaper object
        // Diagnosis: CLSID 05258314-D68F-4573-AEAB-702E19F90433 is registered in Windows 8+ but
        // absent on some Windows Home editions / containers / Server Core. DesktopWallpaperService
        // now auto-detects this and falls back to SystemParametersInfo(SPI_SETDESKWALLPAPER),
        // which works on all Windows editions (live wallpaper via periodic BMP updates).
        if (_controller.Config.RenderMode == WallpaperRenderMode.Desktop)
        {
            // GPU-accelerated swap-chain wallpaper (replaces GetPixelBytes + SetWallpaper)
            // Evidence: Phase B PoC — CanvasSwapChain flip-model works on Win11 24H2+
            DebugLog.Log("[NurAks-Wallpaper] Initializing DesktopWallpaperService (for monitor enumeration)...");
            _desktopWallpaper = new DesktopWallpaperService();
            await _desktopWallpaper.InitializeAsync();
            _desktopMonitors = _desktopWallpaper.GetDesktopMonitors();
            DebugLog.Log($"[NurAks-Wallpaper] DesktopWallpaperService ready: {_desktopMonitors.Count} monitors");

            DebugLog.Log("[NurAks-Wallpaper] Initializing SwapChainDesktopRenderer (GPU flip-model)...");
            _swapChainRenderer = new SwapChainDesktopRenderer(_controller, _renderer);
            _swapChainRenderer.Initialize(_desktopMonitors);
        }
    }

    public void Start()
    {
        lock (_syncRoot)
        {
            if (_isRunning) return;
            _isRunning = true;
            _lastFrameTime = DateTime.UtcNow;
            _fpsTimer.Restart();
        }

        if (_controller.Config.RenderMode == WallpaperRenderMode.Desktop)
        {
            // Desktop wallpaper mode: service is pre-initialized in InitializeAsync()
            // No blocking here — wallpaper restoration happens in Stop()
        }
        else
        {
            // Overlay mode (including underlay for live wallpaper behind desktop icons)
            // WallpaperOverlay initializes with isUnderlay=true, placing the window below
            // desktop icons. Do NOT call BringToFront — it would undo the Z-order positioning.
            _overlay.Show();
        }

        // Phase A: self-healing reliability layer over the desktop host HWNDs.
        StartHealingLayer();

        // Phase C: AdaptiveGlass governor (4s sampler, tiered levers).
        ApplyGovernorConfig(_controller.Config);
        _governor.Start();

        _loopActive = true;
        _renderThread = new Thread(RenderLoop)
        {
            IsBackground = true,
            Name = "NurAksWallpaperLoop"
        };
        _renderThread.Start();
    }

    public void Stop()
    {
        _loopActive = false;
        _renderThread?.Join(2000);
        if (_renderThread?.IsAlive == true)
            _renderThread.Interrupt();
        _renderThread = null;

        // Phase A: stop the healing supervisor before tearing down its targets.
        _healer?.Dispose();
        _healer = null;

        // Always hide the overlay window regardless of mode — it may be visible
        // even when RenderMode is Desktop (e.g. DesktopWallpaperService failed to init
        // and we fell back to Overlay internally).
        _overlay.Hide();

        // Desktop wallpaper mode: restore original wallpaper + detach swap chain
        if (_swapChainRenderer != null)
        {
            _swapChainRenderer.Dispose();
            _swapChainRenderer = null;
        }

        if (_desktopWallpaper != null)
        {
            _desktopWallpaper.RestoreOriginal();
        }

        lock (_syncRoot)
        {
            _isRunning = false;
        }
    }

    public void Toggle()
    {
        if (_isRunning) Stop();
        else Start();
    }

    /// <summary>
    /// Phase A: start the SelfHealingSupervisor over the swap-chain desktop host
    /// layers (Desktop mode only — the overlay path exposes no host HWND yet).
    /// A5: the first frame is primed immediately after start.
    /// </summary>
    private void StartHealingLayer()
    {
        if (_swapChainRenderer == null || !_swapChainRenderer.IsInitialized) return;
        if (_healer != null) return;

        try
        {
            var layers = _swapChainRenderer.Layers;
            _healer = new SelfHealingSupervisor();
            _healer.StateChanged += state =>
            {
                // All transitions logged (Phase A spec section 2) and fed to the
                // Phase C governor: PAUSED_OCCLUDED/DEGRADED -> Paused tier.
                DebugLog.Log($"[NurAks-Wallpaper] Phase A state -> {state}");
                _governor.NotifyHealState(state);
            };
            _healer.PrimeFrameRequested += () => _primeFrame0 = true;           // A5 frame-0 priming
            _healer.Start(layers);
            _primeFrame0 = true;
            DebugLog.Log($"[NurAks-Wallpaper] Phase A self-healing layer active " +
                         $"({layers.Count} host(s), ladder {string.Join('/', SelfHealingSupervisor.LadderMs.Select(ms => ms + "ms"))})");
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[NurAks-Wallpaper] WARN: healing layer failed to start: {ex.GetType().Name}: {ex.Message}");
            _healer = null;
        }
    }

    /// <summary>
    /// Phase C: map WallpaperConfig -> governor. The existing Quality preset
    /// (Low/Medium/High) provides the Always-tier user knobs; GovernorMode
    /// (Auto/Eco/Quality/Always) is the single UI control from spec section 5.
    /// </summary>
    private void ApplyGovernorConfig(WallpaperConfig config)
    {
        (double scale, int fps, float quality) = config.Quality switch
        {
            WallpaperQuality.Low => (0.5, 30, 0.5f),
            WallpaperQuality.Medium => (0.75, Math.Min(config.TargetFps, 60), 0.8f),
            _ => (1.0, config.TargetFps, 1f)
        };
        _governor.SetUserKnobs(scale, fps, quality);
        _governor.SetMode(config.GovernorMode switch
        {
            WallpaperGovernorMode.Eco => GovernorMode.Eco,
            WallpaperGovernorMode.Quality => GovernorMode.Quality,
            WallpaperGovernorMode.Always => GovernorMode.Always,
            _ => GovernorMode.Auto
        });
    }

    /// <summary>Phase C status strip text, e.g. "Auto/Legacy 0.5x/15fps".</summary>
    public string GovernorStatus => _governor.StatusText;

    /// <summary>Phase C current tier for telemetry/status UI.</summary>
    public QualityTier CurrentTier => _governor.Tier;

    /// <summary>Phase A state machine exposure for the status strip / Phase C governor.</summary>
    public HealState CurrentHealState => _healer?.State ?? HealState.DETACHED;

    public void ApplyConfig(WallpaperConfig config)
    {
        lock (_syncRoot)
        {
            // Read old mode BEFORE applying new config so we can detect mode transitions.
            var oldMode = _controller.Config.RenderMode;
            _controller.ApplyConfig(config);
            ApplyGovernorConfig(config); // Phase C: mode + Always knobs follow config
            var newMode = config.RenderMode;
            DebugLog.Log($"[NurAks-Wallpaper] ApplyConfig: oldMode={oldMode}, newMode={newMode}, running={_isRunning}, desktopService={_desktopWallpaper != null}");

            // Handle runtime RenderMode transition (user switches dropdown while running).
            // Hide/show overlay window so it doesn't get "stuck" when switching modes.
            if (_isRunning && oldMode != newMode)
            {
                if (newMode == WallpaperRenderMode.Desktop)
                {
                    if (_desktopWallpaper != null)
                    {
                        // Switching to Desktop mode with a working DesktopWallpaperService
                        _overlay.Hide();
                    }
                    else
                    {
                        // Desktop mode requested but no DesktopWallpaperService —
                        // do NOT silently switch to Overlay. Keep the mode change but
                        // render to overlay (RenderFrameDesktop returns early without
                        // a desktop service, so we fall through to overlay rendering).
                        DebugLog.Log("[WARN] ApplyConfig: Desktop mode requested but DesktopWallpaperService is not initialized. Overlay will continue rendering until wallpaper is applied.");
                    }
                }
                else
                {
                    // Switching to Overlay mode
                    _overlay.Show();
                    // Only bring to front for non-underlay (floating overlay) mode.
                    // Underlay (live wallpaper) must stay behind desktop icons —
                    // BringToFront would undo the Z-order positioning from Show().
                    if (!_overlay.IsUnderlay)
                        _overlay.BringToFront();
                }
            }
        }
    }

    /// <summary>
    /// Static image wallpaper: set a user-picked picture as the Windows desktop background.
    /// Uses IDesktopWallpaper (per-monitor) when the class is available — F10 corrected the
    /// CLSID — and falls back to SPI_SETDESKWALLPAPER otherwise. Returns false if the file is
    /// missing or the shell refuses it.
    /// </summary>
    public async Task<bool> SetStaticImageAsync(string imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || !File.Exists(imagePath))
        {
            DebugLog.Log($"[NurAks-Wallpaper] SetStaticImage: file not found '{imagePath}'");
            return false;
        }

        try
        {
            if (_desktopWallpaper == null)
            {
                _desktopWallpaper = new DesktopWallpaperService();
                await _desktopWallpaper.InitializeAsync();
                DebugLog.Log($"[NurAks-Wallpaper] Static image: desktop service ready (apiMode={_desktopWallpaper.ApiMode})");
            }

            bool applied = _desktopWallpaper.SetWallpaperForAllMonitors(imagePath);
            DebugLog.Log($"[NurAks-Wallpaper] Static image applied={applied}: {imagePath} (apiMode={_desktopWallpaper.ApiMode})");
            return applied;
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "SetStaticImage");
            return false;
        }
    }

    /// <summary>Undo a static image: put back the background captured when the service started.</summary>
    public void ClearStaticImage()
    {
        try
        {
            _desktopWallpaper?.RestoreOriginal();
            DebugLog.Log("[NurAks-Wallpaper] Static image cleared, original background restored");
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "ClearStaticImage");
        }
    }

    /// <summary>
    /// §4.1 monitors sized in PHYSICAL pixels. Initialises the desktop service on demand so
    /// the static-image page can lock its preview to the real monitor aspect without forcing
    /// RenderMode=Desktop (which would start the live engine).
    /// </summary>
    public async Task<IReadOnlyList<DesktopMonitor>> GetMonitorsAsync()
    {
        try
        {
            if (_desktopWallpaper == null)
            {
                _desktopWallpaper = new DesktopWallpaperService();
                await _desktopWallpaper.InitializeAsync();
            }
            _desktopMonitors = _desktopWallpaper.EnumerateMonitorsWithRect();
            DebugLog.Log($"[NurAks-Wallpaper] monitors: {_desktopMonitors.Count} (" +
                         string.Join(", ", _desktopMonitors.Select(m => $"{m.Width}x{m.Height}")) + ")");
            return _desktopMonitors;
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "GetMonitorsAsync");
            return Array.Empty<DesktopMonitor>();
        }
    }

    /// <summary>
    /// §4.3 apply a PNG that <see cref="WallpaperBaker"/> already baked to exact monitor
    /// pixels. Geometry is decided at bake time — Windows is only asked to display a file
    /// that is already the right size, which is why pan/zoom/rotation all survive.
    /// </summary>
    public async Task<bool> SetBakedWallpaperAsync(string bakedPath, string targetMonitorId = "ALL")
    {
        try
        {
            if (_desktopWallpaper == null)
            {
                _desktopWallpaper = new DesktopWallpaperService();
                await _desktopWallpaper.InitializeAsync();
            }
            bool ok = _desktopWallpaper.ApplyBakedWallpaper(bakedPath, targetMonitorId);
            DebugLog.Log($"[NurAks-Wallpaper] SetBakedWallpaper applied={ok} target={targetMonitorId} path={bakedPath}");
            return ok;
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "SetBakedWallpaper");
            return false;
        }
    }

    /// <summary>
    /// Capability contract for the Dashboard: where the live wallpaper sits relative to the
    /// icon layer and whether that placement is PROVEN. "Unsupported" means the shell
    /// structure could not be identified, in which case the engine refuses to claim a live
    /// wallpaper instead of guessing — the graceful-degradation half of the contract.
    /// </summary>
    public string LayerStatus
    {
        get
        {
            string? desktop = _swapChainRenderer?.LayerStatus;
            if (!string.IsNullOrEmpty(desktop) && desktop != "Not attached") return desktop;
            return _controller.Config.RenderMode == WallpaperRenderMode.Desktop
                ? "Unsupported · live wallpaper unavailable"
                : "Overlay underlay (z-order not proven)";
        }
    }

    /// <summary>The picture Windows currently shows, if it resolves to a real image file.</summary>
    public async Task<string?> GetCurrentWallpaperPathAsync()
    {
        try
        {
            if (_desktopWallpaper == null)
            {
                _desktopWallpaper = new DesktopWallpaperService();
                await _desktopWallpaper.InitializeAsync();
            }
            return _desktopWallpaper.GetCurrentWallpaperPath();
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "GetCurrentWallpaperPath");
            return null;
        }
    }

    /// <summary>§4.2 capture the desktop exactly as it is now, immediately before applying.</summary>
    public async Task<WallpaperSnapshot?> TakeWallpaperSnapshotAsync()
    {
        try
        {
            if (_desktopWallpaper == null)
            {
                _desktopWallpaper = new DesktopWallpaperService();
                await _desktopWallpaper.InitializeAsync();
            }
            return _desktopWallpaper.TakeSnapshot();
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "TakeWallpaperSnapshot");
            return null;
        }
    }

    /// <summary>§5 Revert button — one click back to the pre-apply desktop.</summary>
    public async Task<bool> RevertWallpaperAsync(WallpaperSnapshot? snapshot)
    {
        await Task.CompletedTask;
        try
        {
            return _desktopWallpaper?.RevertTo(snapshot) ?? false;
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "RevertWallpaper");
            return false;
        }
    }

    public IReadOnlyList<WallpaperPatternInfo> GetAvailablePatterns() =>
        _controller.GetAvailablePatterns();

    public void SetActivePattern(string? patternId)
    {
        _controller.SetActivePattern(patternId);
    }

    /// <summary>
    /// Render the active pattern once into an offscreen preview target and return
    /// the BGRA8 pixel buffer. Reuses the same WallpaperRenderer.Render path as the
    /// main render loop, but at preview resolution and WITHOUT the fullscreen overlay
    /// (so the in-app preview works even when the wallpaper isn't running).
    /// Returns null when no pattern is active or the device is unavailable (e.g. headless).
    /// </summary>
    public byte[]? RenderPreviewFrame(int width, int height)
    {
        var pattern = _controller.ActivePattern;
        if (pattern is null) return null;

        try
        {
            EnsureDevice();
            if (_device is null) return null;

            if (_previewTarget is null || _previewW != width || _previewH != height)
            {
                _previewTarget?.Dispose();
                _previewTarget = new CanvasRenderTarget(_device, width, height, 96f);
                _previewW = width;
                _previewH = height;
            }

            using (var ds = _previewTarget.CreateDrawingSession())
            {
                var bg = _controller.Config.BackgroundColor;
                ds.Clear(Color.FromArgb(255,
                    (byte)(bg.X * 255), (byte)(bg.Y * 255), (byte)(bg.Z * 255)));
                var time = (float)_previewClock.Elapsed.TotalSeconds;
                var ctx = pattern.BuildContext(_controller.Config, time, width, height);
                _renderer.Render(pattern, ds, ctx, width, height);
            }

            var pixels = _previewTarget.GetPixelBytes();
            return pixels;
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[ERROR] RenderPreviewFrame: {ex.GetType().Name}: {ex.Message}");
            DebugLog.Log($"[ERROR] RenderPreviewFrame: StackTrace: {ex.StackTrace}");
            return null;
        }
    }

    private void EnsureDevice()
    {
        if (_device is null)
            _device = CanvasDevice.GetSharedDevice();
    }

    /// <summary>Render a single frame — called by the render loop.</summary>
    internal void RenderFrame()
    {
        if (!_isRunning) return;

        var now = DateTime.UtcNow;
        float elapsed = (float)(now - _lastFrameTime).TotalMilliseconds;
        _lastFrameTime = now;
        _accumulatedTime += elapsed * 0.001f;

        var pattern = _controller.ActivePattern;
        if (pattern == null) return;

        // Phase C: per-shader quality knob applied at frame boundaries (no mid-frame churn).
        _renderer.ShaderQuality = _governor.ShaderQuality;

        var ctx = pattern.BuildContext(_controller.Config, _accumulatedTime,
            _screenWidth, _screenHeight);

        var renderMode = _controller.Config.RenderMode;
        if (_frameCount % 60 == 0)
            DebugLog.Log($"[NurAks-Wallpaper] RenderFrame: frame={_frameCount}, mode={renderMode}, pattern={pattern?.Name}");

        if (renderMode == WallpaperRenderMode.Desktop)
        {
            // F8: prefer the GPU swap chain whenever it is bound to a live host HWND —
            // 0 CPU readbacks and the Phase C render_scale lever actually applies. The legacy
            // path (GetPixelBytes -> BMP -> SPI_SETDESKWALLPAPER + WM_SETTINGCHANGE broadcast,
            // measured 0.4-6.0 Hz with a CPU readback per frame) is only the fallback for when
            // the swap chain could not be bound to the host window.
            if (_swapChainRenderer is { IsInitialized: true, IsPresentable: true })
            {
                _swapChainRenderer.RenderFrame(pattern!, _accumulatedTime, (float)_governor.CurrentScale);
            }
            else
            {
                RenderFrameDesktop(pattern!, ctx);
            }
        }
        else
        {
            // Overlay mode: draw directly onto the overlay's CanvasDrawingSession
            // Evidence: PatternRenderer.cs:158 — CanvasCommandList for isolated rendering
            using (var ds = _overlay.CreateDrawingSession())
            {
                if (ds != null && pattern != null)
                {
                    _renderer.Render(pattern, ds, ctx, _screenWidth, _screenHeight);
                }
            }
            // Drawing session must be disposed BEFORE Present() so that rendering
            // commands are committed to the CanvasRenderTarget; GetPixelBytes() inside
            // Present() reads while ds is active would return unrendered data.
            _overlay.Present();
        }

        // FPS tracking
        _frameCount++;
        double elapsedSec = _fpsTimer.Elapsed.TotalSeconds;
        if (elapsedSec - _lastFpsUpdate >= 1.0)
        {
            _currentFps = _frameCount / (elapsedSec - _lastFpsUpdate);
            _frameCount = 0;
            _lastFpsUpdate = elapsedSec;
        }
    }

    /// <summary>
    /// Desktop wallpaper mode: render pattern to offscreen target and set
    /// as the actual Windows desktop wallpaper via IDesktopWallpaper.
    ///
    /// Two sub-modes:
    /// - Default (MultiMonitorIndependent=false): single render at primary monitor
    ///   resolution; Windows scales per monitor.
    /// - Independent (MultiMonitorIndependent=true): per-monitor rendering at each
    ///   monitor's native resolution; separate BMP temp file per monitor.
    ///
    /// Uses frame-skipping (~5 FPS) since only RGB color animation needs updating.
    ///
    /// Evidence: WallpaperRenderer.Render — same Render() call, just different CanvasDrawingSession source
    /// Evidence: DesktopWallpaperService.SetWallpaperForAllMonitors — saves BGRA bytes as BMP
    /// </summary>
    private void RenderFrameDesktop(IWallpaperPattern pattern, WallpaperPatternContext ctx)
    {
        _frameCounter++;
        if (_frameCounter % DesktopFrameSkip != 0) return;

        if (_desktopWallpaper == null) return;
        EnsureDevice();
        if (_device == null) return;

        var config = _controller.Config;
        var monitors = _desktopMonitors ?? _desktopWallpaper.GetDesktopMonitors();

        if (_frameCounter == DesktopFrameSkip)
            DebugLog.Log($"[NurAks-Wallpaper] RenderFrameDesktop: setting wallpaper for {monitors.Count} monitors");

        if (config.MultiMonitorIndependent && monitors.Count > 0)
        {
            foreach (var monitor in monitors)
            {
                EnsureDesktopTarget(monitor.Width, monitor.Height);
                if (_desktopTarget == null) return;

                var monitorCtx = pattern.BuildContext(config, _accumulatedTime,
                    monitor.Width, monitor.Height);

                using (var ds = _desktopTarget.CreateDrawingSession())
                {
                    var bg = config.BackgroundColor;
                    ds.Clear(Color.FromArgb(255,
                        (byte)(bg.X * 255), (byte)(bg.Y * 255), (byte)(bg.Z * 255)));
                    _renderer.Render(pattern, ds, monitorCtx, monitor.Width, monitor.Height);
                }

                var pixels = _desktopTarget.GetPixelBytes();
                if (pixels != null)
                {
                    _desktopWallpaper.SetWallpaperForMonitor(monitor.MonitorID, pixels,
                        monitor.Width, monitor.Height);
                }
            }
        }
        else
        {
            // Single render: primary monitor resolution, same wallpaper for all monitors
            EnsureDesktopTarget(_screenWidth, _screenHeight);
            if (_desktopTarget == null) return;

            using (var ds = _desktopTarget.CreateDrawingSession())
            {
                var bg = config.BackgroundColor;
                ds.Clear(Color.FromArgb(255,
                    (byte)(bg.X * 255), (byte)(bg.Y * 255), (byte)(bg.Z * 255)));
                _renderer.Render(pattern, ds, ctx, _screenWidth, _screenHeight);
            }

            var pixels = _desktopTarget.GetPixelBytes();
            if (pixels != null)
            {
                _desktopWallpaper.SetWallpaperForAllMonitors(pixels, _screenWidth, _screenHeight);
            }
        }
    }

    private void EnsureDesktopTarget(int width, int height)
    {
        if (_desktopTarget != null && _desktopW == width && _desktopH == height)
            return;

        EnsureDevice();
        if (_device == null) return;

        _desktopTarget?.Dispose();
        _desktopTarget = new CanvasRenderTarget(_device, width, height, 96f);
        _desktopW = width;
        _desktopH = height;
    }

    /// <summary>
    /// Evidence: GA017-CP004 learned memory: "Thread.Sleep(16) without compensation
    /// = always sub-60fps". This render loop uses elapsed-frame compensation
    /// to achieve true 60fps.
    /// </summary>
    private void RenderLoop()
    {
        // Evidence: GA017-CP001: fxc path uses Windows Kits 10.0.26100.0
        // Frame target derived per-iteration from the Phase C governor tier
        // (Quality 60/120, Eco 30, Legacy 15, Paused 0 handled by the pause branch).
        DebugLog.Log("[NurAks-Wallpaper] RenderLoop: started");
        while (_loopActive)
        {
            _frameStopwatch.Restart();
            try
            {
                // Phase A A2/A3: while occluded or DEGRADED (ladder ceiling) keep the
                // swap chain warm but stop pumping frames — the supervisor's 500ms probe
                // wakes this loop through the state change; no busy waiting here.
                // Phase C: the Paused tier stops the pump the same way.
                var healState = _healer?.State ?? HealState.ATTACHED;
                bool paused = healState is HealState.PAUSED_OCCLUDED or HealState.DEGRADED
                              || _governor.IsPaused || _governor.TargetFps <= 0;
                if (paused && !_primeFrame0)
                {
                    _frameStopwatch.Stop();
                    Thread.Sleep(250);
                    continue;
                }

                RenderFrame();
                _primeFrame0 = false; // A5: frame-0 priming consumed (start/unlock/resume)
            }
            catch (ObjectDisposedException) { break; }
            catch (Exception ex)
            {
                DebugLog.Log($"[NurAks-Wallpaper] RenderLoop error: {ex.GetType().Name}: {ex.Message}");
                DebugLog.Log($"[NurAks-Wallpaper] StackTrace: {ex.StackTrace}");
                if (!_loopActive) break;
            }

            _frameStopwatch.Stop();

            // Phase C: tier-driven pacing (60/30/15 fps) with the same drift
            // compensation GA017-CP004 validated (Thread.Sleep(16) without
            // compensation = always sub-60fps).
            var targetFrame = TimeSpan.FromMilliseconds(1000.0 / Math.Max(1, _governor.TargetFps));
            var sleep = targetFrame - _frameStopwatch.Elapsed;
            if (sleep > TimeSpan.Zero)
                Thread.Sleep(sleep);
        }
        DebugLog.Log("[NurAks-Wallpaper] RenderLoop: stopped");
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            Stop();
            _governor.Dispose(); // Phase C
            _renderer.Dispose();
            _controller.Dispose();
            _overlay.Dispose();
            _desktopWallpaper?.Dispose();
            _desktopTarget?.Dispose();
            _swapChainRenderer?.Dispose();
            _device?.Dispose();
            _disposed = true;
        }
    }

    ~WallpaperEngine() => Dispose(false);
}

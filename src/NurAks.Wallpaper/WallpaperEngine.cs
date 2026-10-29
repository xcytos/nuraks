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

    public void ApplyConfig(WallpaperConfig config)
    {
        lock (_syncRoot)
        {
            // Read old mode BEFORE applying new config so we can detect mode transitions.
            var oldMode = _controller.Config.RenderMode;
            _controller.ApplyConfig(config);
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

        var ctx = pattern.BuildContext(_controller.Config, _accumulatedTime,
            _screenWidth, _screenHeight);

        var renderMode = _controller.Config.RenderMode;
        if (_frameCount % 60 == 0)
            DebugLog.Log($"[NurAks-Wallpaper] RenderFrame: frame={_frameCount}, mode={renderMode}, pattern={pattern?.Name}");

        if (renderMode == WallpaperRenderMode.Desktop)
        {
            // Legacy desktop wallpaper path
            if (_desktopWallpaper != null)
            {
                RenderFrameDesktop(pattern!, ctx);
            }
            // Swap chain path as experimental fallback
            else if (_swapChainRenderer != null && _swapChainRenderer.IsInitialized)
            {
                if (_frameCount % _controller.Config.TargetFps == 0 || _frameCounter % DesktopFrameSkip == 0)
                {
                    _swapChainRenderer.RenderFrame(pattern!, _accumulatedTime);
                }
                _frameCounter++;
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
        // Frame target: 16.666ms per frame at 60fps
        var targetFrame = TimeSpan.FromMilliseconds(1000.0 / _controller.Config.TargetFps);

        DebugLog.Log("[NurAks-Wallpaper] RenderLoop: started");
        while (_loopActive)
        {
            _frameStopwatch.Restart();
            try
            {
                RenderFrame();
            }
            catch (ObjectDisposedException) { break; }
            catch (Exception ex)
            {
                DebugLog.Log($"[NurAks-Wallpaper] RenderLoop error: {ex.GetType().Name}: {ex.Message}");
                DebugLog.Log($"[NurAks-Wallpaper] StackTrace: {ex.StackTrace}");
                if (!_loopActive) break;
            }

            _frameStopwatch.Stop();

            // Drift-compensated sleep: subtract actual work time from target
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

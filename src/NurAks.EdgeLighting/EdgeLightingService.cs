using System.Diagnostics;
using Microsoft.Graphics.Canvas;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Core;
using NurAks.Core.Interop;
using NurAks.Core.Rendering;

namespace NurAks.EdgeLighting;

/// <summary>
/// Service that manages edge lighting rendering on the overlay.
/// </summary>
public class EdgeLightingService : IEdgeLightingService
{
    private readonly OverlayEngine _overlayEngine;
    private readonly EdgeLightingController _controller;
    private readonly EdgeLightingRenderer _renderer;
    private readonly object _syncRoot = new();
    private RenderEngine _renderEngine;
    private Thread? _renderThread;
    private volatile bool _isRunning;
    private volatile bool _renderLoopActive;
    private bool _disposed;
    private DateTime _lastFrameTime;
    private IntPtr _lastForegroundWindow;
    private DateTime _lastTopmostAssertion = DateTime.MinValue;
    private readonly Stopwatch _frameStopwatch = new();

    public EdgeLightingController Controller => _controller;
    public bool IsRunning => _isRunning;

    public EdgeLightingService()
    {
        _overlayEngine = new OverlayEngine();
        _controller = new EdgeLightingController();
        _renderer = new EdgeLightingRenderer();
        _renderEngine = new RenderEngine();
    }

    /// <summary>Initialize the service and overlay.</summary>
    public async Task InitializeAsync()
    {
        await _overlayEngine.InitializeAsync();
        int screenW = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
        int screenH = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);
        _renderEngine.Initialize(screenW, screenH);
    }

    /// <summary>Start rendering edge lighting.</summary>
    public void Start()
    {
        if (_overlayEngine.Overlay == null)
            throw new InvalidOperationException("Overlay not initialized");

        lock (_syncRoot)
        {
            if (_isRunning) return;
            _isRunning = true;
            _lastFrameTime = DateTime.UtcNow;
        }

        _overlayEngine.Show();
        _overlayEngine.BringToFront();

        _renderLoopActive = true;
        _renderThread = new Thread(RenderLoop)
        {
            IsBackground = true,
            Name = "NurAksRenderLoop"
        };
        _renderThread.Start();
    }

    /// <summary>Stop rendering.</summary>
    public void Stop()
    {
        _renderLoopActive = false;
        _renderThread?.Join(2000);
        if (_renderThread?.IsAlive == true)
            _renderThread.Interrupt();
        _renderThread = null;

        _overlayEngine.Hide();

        lock (_syncRoot)
        {
            _isRunning = false;
        }
    }

    /// <summary>Toggle rendering on/off.</summary>
    public void Toggle()
    {
        if (_isRunning) Stop();
        else Start();
    }

    /// <summary>Update configuration and apply.</summary>
    public void ApplyConfig(EdgeLightingConfig config)
    {
        lock (_syncRoot)
        {
            _controller.UpdateConfig(config);
        }
    }

    /// <summary>Apply the latest hardware theme, or clear it (null) to fall back to manual colors.</summary>
    public void ApplyHardwareTheme(HardwareThemeData? theme)
    {
        lock (_syncRoot)
        {
            _controller.ApplyHardwareTheme(theme);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<PatternInfo> GetAvailablePatterns()
    {
        return _renderer.PatternRegistry.Patterns
            .Select(kv => new PatternInfo { Id = kv.Key, Name = kv.Value.Name })
            .ToList();
    }

    /// <inheritdoc />
    public void SetActivePattern(string? patternId)
    {
        _renderer.ActivePattern = string.IsNullOrEmpty(patternId)
            ? null
            : _renderer.PatternRegistry.Get(patternId);
    }

    /// <summary>Render a frame.</summary>
    public void RenderFrame()
    {
        if (!_isRunning) return;

        KeepOverlayOnTop();

        var now = DateTime.UtcNow;
        float elapsed = (float)(now - _lastFrameTime).TotalMilliseconds;
        _lastFrameTime = now;

        _renderEngine.BeginFrame();
        _renderEngine.Clear();

        using var ds = _renderEngine.BeginDrawing();
        if (ds != null)
        {
            lock (_syncRoot)
            {
                _controller.Update(elapsed);
                _renderer.Render(ds, _controller.State, _renderEngine.Width, _renderEngine.Height, elapsed);
            }
        }

        _renderEngine.EndFrame();

        var pixels = _renderEngine.GetPixelBytes();
        if (pixels != null && _overlayEngine.Overlay is OverlayWindow overlay)
        {
            overlay.Update(pixels, _renderEngine.Width, _renderEngine.Height);
        }
    }

    /// <summary>
    /// Keeps the overlay on top of the desktop. When the foreground window changes
    /// (app switch, fullscreen app, etc.) the OS can cover or demote the overlay,
    /// so we re-assert TOPMOST z-order and visibility.
    /// </summary>
    private void KeepOverlayOnTop()
    {
        var overlay = _overlayEngine.Overlay as OverlayWindow;
        if (overlay == null || !_isRunning) return;

        var now = DateTime.UtcNow;
        IntPtr foreground = Win32.GetForegroundWindow();

        bool foregroundChanged = foreground != _lastForegroundWindow;
        bool periodic = (now - _lastTopmostAssertion).TotalMilliseconds >= 500;
        bool visibleButCovered = foregroundChanged && foreground != IntPtr.Zero;

        if (foregroundChanged)
            _lastForegroundWindow = foreground;

        if (periodic || visibleButCovered)
        {
            if (!overlay.IsVisible)
                overlay.Show();

            overlay.BringToFront();
            _lastTopmostAssertion = now;
        }
    }

    private void RenderLoop()
    {
        while (_renderLoopActive)
        {
            _frameStopwatch.Restart();
            try
            {
                RenderFrame();
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[NurAks] RenderLoop error: {ex.Message}");
                if (!_renderLoopActive) break;
            }

            _frameStopwatch.Stop();
            int elapsedMs = (int)_frameStopwatch.ElapsedMilliseconds;
            Thread.Sleep(Math.Max(0, 16 - elapsedMs));
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            Stop();
            _overlayEngine.Dispose();
            _controller.Dispose();
            _renderer.Dispose();
            _renderEngine.Dispose();
            _disposed = true;
        }
    }

    ~EdgeLightingService()
    {
        Dispose(false);
    }
}

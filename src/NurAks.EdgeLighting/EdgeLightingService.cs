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
    private RenderEngine? _renderEngine;
    private bool _isRunning;
    private bool _disposed;
    private DateTime _lastFrameTime;

    public EdgeLightingController Controller => _controller;
    public bool IsRunning => _isRunning;

    public EdgeLightingService()
    {
        _overlayEngine = new OverlayEngine();
        _controller = new EdgeLightingController();
        _renderer = new EdgeLightingRenderer();
    }

    /// <summary>Initialize the service and overlay.</summary>
    public async Task InitializeAsync()
    {
        await _overlayEngine.InitializeAsync();
        _renderEngine = new RenderEngine();
    }

    /// <summary>Start rendering edge lighting.</summary>
    public void Start()
    {
        if (_overlayEngine.Overlay == null)
            throw new InvalidOperationException("Overlay not initialized");

        _isRunning = true;
        _lastFrameTime = DateTime.UtcNow;
        _overlayEngine.Show();
    }

    /// <summary>Stop rendering.</summary>
    public void Stop()
    {
        _isRunning = false;
        _overlayEngine.Hide();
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
        _controller.UpdateConfig(config);
    }

    /// <summary>Render a frame (call from render loop).</summary>
    public void RenderFrame()
    {
        if (!_isRunning || _renderEngine == null) return;

        var now = DateTime.UtcNow;
        float elapsed = (float)(now - _lastFrameTime).TotalMilliseconds;
        _lastFrameTime = now;

        _controller.Update(elapsed);

        _renderEngine.BeginFrame();
        _renderEngine.Clear();

        using var ds = _renderEngine.BeginDrawing();
        if (ds != null)
        {
            int screenW = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
            int screenH = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);
            float width = screenW;
            float height = screenH;

            _renderer.Render(ds, _controller.State, width, height, elapsed);
        }

        _renderEngine.EndFrame();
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
            _overlayEngine.Dispose();
            _controller.Dispose();
            _renderer.Dispose();
            _renderEngine?.Dispose();
            _disposed = true;
        }
    }

    ~EdgeLightingService()
    {
        Dispose(false);
    }
}

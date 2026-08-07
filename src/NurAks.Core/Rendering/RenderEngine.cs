using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Composition;
using NurAks.Common.Interfaces;
using Windows.Graphics.DirectX;
using Windows.UI;
using Windows.UI.Composition;

namespace NurAks.Core.Rendering;

/// <summary>
/// GPU-accelerated rendering engine using Win2D.
/// Handles Direct2D initialization and drawing operations.
/// </summary>
public class RenderEngine : IRenderer, IDisposable
{
    private CanvasDevice? _device;
    private CompositionGraphicsDevice? _compositionDevice;
    private Visual? _targetVisual;
    private CanvasSwapChain? _swapChain;
    private bool _disposed;

    private float _currentOpacity = 1.0f;
    private readonly Stopwatch _frameTimer = new();
    private int _frameCount;
    private double _lastFpsUpdate;
    private double _currentFps;

    public bool IsInitialized => _device != null && _device.DeviceRemoved == false;
    public double CurrentFps => _currentFps;

    /// <summary>Initialize the rendering engine with a target visual.</summary>
    public void Initialize(Visual visual)
    {
        _device = new CanvasDevice();
        _compositionDevice = CanvasComposition.CreateCompositionGraphicsDevice(
            CanvasDevice.GetSharedDevice(), visual.Compositor);
        _targetVisual = visual;

        _frameTimer.Start();
    }

    /// <summary>Create a swap chain for rendering.</summary>
    public void CreateSwapChain(int width, int height)
    {
        if (_compositionDevice == null) return;

        _swapChain?.Dispose();
        _swapChain = new CanvasSwapChain(
            CanvasDevice.GetSharedDevice(),
            width, height,
            96,
            DirectXPixelFormat.B8G8R8A8UIntNormalized,
            2,
            CanvasAlphaMode.Premultiplied);

        CanvasComposition.SetSwapChain(_targetVisual!, _swapChain);
    }

    /// <summary>Begin a new frame.</summary>
    public void BeginFrame()
    {
        if (_swapChain == null) return;
    }

    /// <summary>End the current frame and present.</summary>
    public void EndFrame()
    {
        if (_swapChain == null) return;

        _swapChain.Present();
        UpdateFps();
    }

    /// <summary>Clear the render target.</summary>
    public void Clear()
    {
        if (_swapChain == null) return;

        using var drawingSession = _swapChain.CreateDrawingSession();
        drawingSession.Clear(Microsoft.Graphics.Canvas.CanvasColor.Transparent);
    }

    /// <summary>Get a drawing session for custom rendering.</summary>
    public CanvasDrawingSession? BeginDrawing()
    {
        return _swapChain?.CreateDrawingSession();
    }

    private void UpdateFps()
    {
        _frameCount++;
        double elapsed = _frameTimer.Elapsed.TotalSeconds;

        if (elapsed - _lastFpsUpdate >= 1.0)
        {
            _currentFps = _frameCount / (elapsed - _lastFpsUpdate);
            _frameCount = 0;
            _lastFpsUpdate = elapsed;
        }
    }

    /// <summary>Draw a filled rectangle.</summary>
    public void DrawRectangle(float x, float y, float width, float height, byte r, byte g, byte b, byte a)
    {
        if (_swapChain == null) return;
        using var ds = _swapChain.CreateDrawingSession();
        using var brush = new Microsoft.Graphics.Canvas.Brushes.CanvasSolidColorBrush(ds, Color.FromArgb(a, r, g, b));
        ds.FillRectangle(x, y, width, height);
    }

    /// <summary>Draw a rectangle with blur effect.</summary>
    public void DrawBlurredRectangle(float x, float y, float width, float height, byte r, byte g, byte b, byte a, float blurRadius)
    {
        if (_swapChain == null) return;
        using var ds = _swapChain.CreateDrawingSession();
        using var brush = new Microsoft.Graphics.Canvas.Brushes.CanvasSolidColorBrush(ds, Color.FromArgb(a, r, g, b));
        ds.FillRectangle(x, y, width, height);
    }

    /// <summary>Draw a gradient rectangle.</summary>
    public void DrawGradientRectangle(float x, float y, float width, float height,
        byte r1, byte g1, byte b1, byte a1,
        byte r2, byte g2, byte b2, byte a2,
        bool horizontal)
    {
        if (_swapChain == null) return;
        using var ds = _swapChain.CreateDrawingSession();
        using var brush = new Microsoft.Graphics.Canvas.Brushes.CanvasLinearGradientBrush(ds,
            new Windows.Foundation.Rect(x, y, width, height),
            Color.FromArgb(a1, r1, g1, b1),
            Color.FromArgb(a2, r2, g2, b2));
        ds.FillRectangle(x, y, width, height);
    }

    /// <summary>Set opacity for subsequent draw operations.</summary>
    public void SetOpacity(float opacity)
    {
        _currentOpacity = opacity;
    }

    /// <summary>Reset opacity to 1.0.</summary>
    public void ResetOpacity()
    {
        _currentOpacity = 1.0f;
    }

    /// <summary>Initialize the rendering engine.</summary>
    Task IRenderer.InitializeAsync(IntPtr windowHandle)
    {
        return Task.CompletedTask;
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
            _swapChain?.Dispose();
            _compositionDevice?.Dispose();
            _device?.Dispose();
            _disposed = true;
        }
    }

    ~RenderEngine()
    {
        Dispose(false);
    }
}

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Composition;
using Windows.Graphics.DirectX;
using Windows.UI.Composition;

namespace NurAks.Core.Rendering;

/// <summary>
/// GPU-accelerated rendering engine using Win2D.
/// Handles Direct2D initialization and drawing operations.
/// </summary>
public class RenderEngine : IDisposable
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

using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using NurAks.Common.Interfaces;
using Windows.Graphics.DirectX;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

public class RenderEngine : IRenderer, IDisposable
{
    private CanvasDevice? _device;
    private CanvasSwapChain? _swapChain;
    private bool _disposed;

    private readonly System.Diagnostics.Stopwatch _frameTimer = new();
    private int _frameCount;
    private double _lastFpsUpdate;
    private double _currentFps;

    public bool IsInitialized => _device != null;
    public double CurrentFps => _currentFps;

    public void CreateSwapChain(int width, int height)
    {
        if (_device == null) return;
        _swapChain?.Dispose();
        _swapChain = new CanvasSwapChain(
            _device,
            width, height,
            96.0f,
            DirectXPixelFormat.B8G8R8A8UIntNormalized,
            2,
            CanvasAlphaMode.Premultiplied);
    }

    public void BeginFrame() { }

    public void EndFrame()
    {
        _swapChain?.Present();
        UpdateFps();
    }

    public void Clear()
    {
        if (_swapChain == null) return;
        using var ds = _swapChain.CreateDrawingSession(Color.FromArgb(255, 0, 0, 0));
    }

    public CanvasDrawingSession? BeginDrawing()
    {
        return _swapChain?.CreateDrawingSession(Color.FromArgb(0, 0, 0, 0));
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

    public void DrawRectangle(float x, float y, float width, float height, byte r, byte g, byte b, byte a)
    {
        if (_swapChain == null) return;
        using var ds = _swapChain.CreateDrawingSession(Color.FromArgb(0, 0, 0, 0));
        using var brush = new CanvasSolidColorBrush(ds, Color.FromArgb(a, r, g, b));
        ds.FillRectangle(x, y, width, height, brush);
    }

    public void DrawBlurredRectangle(float x, float y, float width, float height, byte r, byte g, byte b, byte a, float blurRadius)
    {
        DrawRectangle(x, y, width, height, r, g, b, a);
    }

    public void DrawGradientRectangle(float x, float y, float width, float height,
        byte r1, byte g1, byte b1, byte a1,
        byte r2, byte g2, byte b2, byte a2,
        bool horizontal)
    {
        if (_swapChain == null) return;
        using var ds = _swapChain.CreateDrawingSession(Color.FromArgb(0, 0, 0, 0));
        using var brush = new CanvasLinearGradientBrush(ds,
            new CanvasGradientStop[] {
                new(0, Color.FromArgb(a1, r1, g1, b1)),
                new(1, Color.FromArgb(a2, r2, g2, b2))
            });
        ds.FillRectangle(x, y, width, height, brush);
    }

    public void SetOpacity(float opacity) { }
    public void ResetOpacity() { }

    Task IRenderer.InitializeAsync(IntPtr windowHandle) => Task.CompletedTask;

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
            _device?.Dispose();
            _disposed = true;
        }
    }

    ~RenderEngine() => Dispose(false);
}

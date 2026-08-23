using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using NurAks.Common.Interfaces;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

public class RenderEngine : IRenderer, IDisposable
{
    private CanvasDevice? _device;
    private CanvasRenderTarget? _renderTarget;
    private bool _disposed;
    private bool _ownsDevice = false; // GetSharedDevice() → we don't own it

    private readonly System.Diagnostics.Stopwatch _frameTimer = new();
    private int _frameCount;
    private double _lastFpsUpdate;
    private double _currentFps;

    public bool IsInitialized => _renderTarget != null;
    public double CurrentFps => _currentFps;
    public int Width { get; private set; }
    public int Height { get; private set; }

    /// <summary>Initialize the render target at the given size.</summary>
    public void Initialize(int width, int height)
    {
        _device ??= CanvasDevice.GetSharedDevice();
        _renderTarget?.Dispose();
        _renderTarget = new CanvasRenderTarget(_device, width, height, 96.0f);
        Width = width;
        Height = height;
        _frameTimer.Restart();
    }

    public void BeginFrame() { }

    public void EndFrame()
    {
        UpdateFps();
    }

    public void Clear() { }

    public CanvasDrawingSession? BeginDrawing()
    {
        if (_renderTarget == null)
            throw new InvalidOperationException("RenderEngine not initialized");
        var ds = _renderTarget.CreateDrawingSession();
        ds?.Clear(Color.FromArgb(0, 0, 0, 0));
        return ds;
    }

    /// <summary>Get the current frame as premultiplied BGRA pixel bytes.</summary>
    public byte[]? GetPixelBytes()
    {
        return _renderTarget?.GetPixelBytes();
    }

    private void UpdateFps()
    {
        _frameCount++;
        double elapsed = _frameTimer.Elapsed.TotalSeconds;
        double delta = elapsed - _lastFpsUpdate;
        if (delta >= 1.0)
        {
            _currentFps = delta > 0 ? _frameCount / delta : 0;
            _frameCount = 0;
            _lastFpsUpdate = elapsed;
        }
    }

    public void DrawRectangle(float x, float y, float width, float height, byte r, byte g, byte b, byte a)
    {
        if (_renderTarget == null) return;
        using var ds = _renderTarget.CreateDrawingSession();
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
        if (_renderTarget == null) return;
        using var ds = _renderTarget.CreateDrawingSession();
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
            _renderTarget?.Dispose();
            if (_ownsDevice)
                _device?.Dispose();
            _disposed = true;
        }
    }

    ~RenderEngine() => Dispose(false);
}

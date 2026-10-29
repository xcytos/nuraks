using Microsoft.Graphics.Canvas;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Core;
using System.Runtime.InteropServices;
using System.Numerics;
using Color = Windows.UI.Color;

namespace NurAks.Wallpaper;

/// <summary>
/// Wallpaper overlay window for rendering behind desktop icons (underlay mode)
/// or as a floating overlay above all windows.
///
/// Underlay mode: window is a CHILD of WorkerW (wallpaper layer) via SetParent.
/// Renders via CanvasRenderTarget + GetPixelBytes + GDI BitBlt, because
/// UpdateLayeredWindow (blt-model) does NOT work on child windows.
///
/// Evidence: OverlayWindow logs show UpdateLayeredWindow result=False, lastError=87
/// (ERROR_INVALID_PARAMETER) when window is WS_CHILD.
/// Evidence: DesktopLayerHost.cs:74 — SetParent(hwnd, workerW) for Classic topology.
/// </summary>
public class WallpaperOverlay : IDisposable
{
    private CanvasDevice? _device;
    private CanvasRenderTarget? _target;
    private OverlayWindow? _window;
    private int _width;
    private int _height;
    private bool _disposed;
    private bool _isVisible;
    private readonly float _dpi = 96f;

    public bool IsVisible => _isVisible;
    public bool IsUnderlay => _window?.IsUnderlay ?? false;

    public async Task InitializeAsync(int width, int height, IEnumerable<IntPtr> displayHandles)
    {
        _device = CanvasDevice.GetSharedDevice();
        _width = width;
        _height = height;

        _window = new OverlayWindow();
        await _window.CreateAsync(isUnderlay: true);
        _window.Show();
        _isVisible = true;

        EnsureRenderTarget(width, height);
    }

    /// <summary>Ensure the CanvasRenderTarget is sized correctly for the target screen.</summary>
    internal void EnsureRenderTarget(int width, int height)
    {
        if (_target != null && _target.SizeInPixels.Width == width && _target.SizeInPixels.Height == height)
            return;

        _target?.Dispose();
        _target = new CanvasRenderTarget(_device!, width, height, _dpi);
        _width = width;
        _height = height;
    }

    public void EnsureRenderTarget(CanvasDevice device, int width, int height)
    {
        _device = device;
        EnsureRenderTarget(width, height);
    }

    /// <summary>Begin a drawing session on the overlay's render target.</summary>
    public CanvasDrawingSession? CreateDrawingSession()
    {
        if (_target == null) return null;
        var ds = _target.CreateDrawingSession();
        // For testing: use orange to verify visibility (transparent would show wallpaper)
        if (_window?.IsUnderlay == true)
            ds.Clear(Color.FromArgb(255, 255, 165, 0)); // orange test color, OPAQUE
        else
            ds.Clear(Color.FromArgb(0, 0, 0, 0));
        return ds;
    }

    /// <summary>Present the rendered frame. Underlay uses BitBlt; overlay uses UpdateLayeredWindow.</summary>
    public void Present()
    {
        if (_target == null || _window == null) return;

        var pixels = _target.GetPixelBytes();
        _window.Update(pixels, _width, _height);
    }

    public void Show()
    {
        if (_window != null)
        {
            _window.Show();
            _isVisible = true;
        }
    }

    public void Hide()
    {
        if (_window != null)
        {
            _window.Hide();
            _isVisible = false;
        }
    }

    public void BringToFront()
    {
        if (_window != null)
            _window.BringToFront();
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
            _target?.Dispose();
            _window?.Dispose();
            _disposed = true;
        }
    }

    ~WallpaperOverlay() => Dispose(false);
}

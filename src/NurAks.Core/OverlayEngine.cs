using NurAks.Common.Interfaces;

namespace NurAks.Core;

/// <summary>
/// Core overlay engine that manages overlay windows and rendering.
/// </summary>
public class OverlayEngine : IDisposable
{
    private readonly OverlayManager _overlayManager;
    private bool _disposed;

    public IOverlay? Overlay => _overlayManager.Overlay;

    public OverlayEngine()
    {
        _overlayManager = new OverlayManager();
    }

    /// <summary>Initialize the overlay engine.</summary>
    public async Task InitializeAsync()
    {
        await _overlayManager.InitializeAsync();
    }

    /// <summary>Show overlay.</summary>
    public void Show() => _overlayManager.Show();

    /// <summary>Hide overlay.</summary>
    public void Hide() => _overlayManager.Hide();

    /// <summary>Bring overlay to front.</summary>
    public void BringToFront() => _overlayManager.BringToFront();

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _overlayManager.Dispose();
            _disposed = true;
        }
    }

    ~OverlayEngine()
    {
        Dispose(false);
    }
}

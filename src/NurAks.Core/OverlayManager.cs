using NurAks.Common.Interfaces;

namespace NurAks.Core;

/// <summary>
/// Manages overlay windows.
/// V1: Single monitor support.
/// V2+: Multi-monitor support ready.
/// </summary>
public class OverlayManager : IDisposable
{
    private readonly MonitorManager _monitorManager;
    private IOverlay? _overlay;
    private bool _disposed;

    public IOverlay? Overlay => _overlay;
    public MonitorManager MonitorManager => _monitorManager;

    public OverlayManager()
    {
        _monitorManager = new MonitorManager();
    }

    /// <summary>Initialize overlay for primary monitor.</summary>
    public async Task InitializeAsync()
    {
        _monitorManager.Refresh();

        var monitor = _monitorManager.PrimaryMonitor;
        if (monitor == null)
            throw new InvalidOperationException("No primary monitor found");

        _overlay = new OverlayWindow();
        await _overlay.CreateAsync();
        _overlay.Show();
    }

    /// <summary>Show overlay.</summary>
    public void Show() => _overlay?.Show();

    /// <summary>Hide overlay.</summary>
    public void Hide() => _overlay?.Hide();

    /// <summary>Bring overlay to front.</summary>
    public void BringToFront() => _overlay?.BringToFront();

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _overlay?.Dispose();
            _disposed = true;
        }
    }

    ~OverlayManager()
    {
        Dispose(false);
    }
}

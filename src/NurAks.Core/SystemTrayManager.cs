using System.Diagnostics;
using System.Windows.Forms;

namespace NurAks.Core;

/// <summary>
/// Manages system tray icon and notifications.
/// </summary>
public class SystemTrayManager : IDisposable
{
    private NotifyIcon? _trayIcon;
    private bool _disposed;

    public bool IsVisible => _trayIcon?.Visible ?? false;

    /// <summary>Initialize system tray icon.</summary>
    public void Initialize(Action onShow, Action onExit, Action onToggle)
    {
        _trayIcon = new NotifyIcon
        {
            Text = "NurAks",
            Visible = true,
            ContextMenuStrip = new ContextMenuStrip()
        };

        _trayIcon.ContextMenuStrip.Items.Add("Show Dashboard", null, (s, e) => onShow?.Invoke());
        _trayIcon.ContextMenuStrip.Items.Add("-");
        _trayIcon.ContextMenuStrip.Items.Add("Toggle Edge Lighting", null, (s, e) => onToggle?.Invoke());
        _trayIcon.ContextMenuStrip.Items.Add("-");
        _trayIcon.ContextMenuStrip.Items.Add("Exit", null, (s, e) => onExit?.Invoke());

        _trayIcon.DoubleClick += (s, e) => onShow?.Invoke();
    }

    /// <summary>Update tray icon tooltip.</summary>
    public void UpdateTooltip(string text)
    {
        if (_trayIcon != null)
            _trayIcon.Text = text;
    }

    /// <summary>Show notification.</summary>
    public void ShowNotification(string title, string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        _trayIcon?.ShowBalloonTip(2000, title, message, icon);
    }

    /// <summary>Hide tray icon.</summary>
    public void Hide()
    {
        if (_trayIcon != null)
            _trayIcon.Visible = false;
    }

    /// <summary>Show tray icon.</summary>
    public void Show()
    {
        if (_trayIcon != null)
            _trayIcon.Visible = true;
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
            _trayIcon?.Dispose();
            _disposed = true;
        }
    }

    ~SystemTrayManager()
    {
        Dispose(false);
    }
}

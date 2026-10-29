namespace NurAks.Common.Interfaces;

/// <summary>
/// Transparent overlay window interface.
/// Manages the window that renders above the desktop.
/// </summary>
public interface IOverlay : IDisposable
{
    /// <summary>Whether the overlay is currently visible.</summary>
    bool IsVisible { get; }

    /// <summary>Handle to the overlay window.</summary>
    IntPtr WindowHandle { get; }

    /// <summary>Create and show the overlay window. If isUnderlay is true, places window
    /// behind desktop icons for live wallpaper mode.</summary>
    Task CreateAsync(bool isUnderlay = false);

    /// <summary>Hide the overlay window.</summary>
    void Hide();

    /// <summary>Show the overlay window.</summary>
    void Show();

    /// <summary>Resize the overlay to match monitor bounds.</summary>
    void Resize(int x, int y, int width, int height);

    /// <summary>Bring overlay to top of z-order (below taskbar).</summary>
    void BringToFront();

    /// <summary>Get DPI scale factor for this monitor.</summary>
    float GetScaleFactor();
}

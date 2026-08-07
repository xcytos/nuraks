using NurAks.Common.Models;

namespace NurAks.Common.Interfaces;

/// <summary>
/// Observes the current hardware theme from the Hardware Context Runtime.
/// </summary>
public interface IHardwareThemeObserver : IDisposable
{
    /// <summary>Whether the WebSocket connection is currently open.</summary>
    bool IsConnected { get; }

    /// <summary>The latest theme snapshot.</summary>
    HardwareThemeData CurrentTheme { get; }

    /// <summary>Raised on every theme change (including the initial theme.current).</summary>
    event Action<HardwareThemeData>? ThemeChanged;

    /// <summary>Raised when connection state changes.</summary>
    event Action<bool>? ConnectionChanged;

    /// <summary>Connect and subscribe to theme notifications.</summary>
    Task<bool> ConnectAsync();

    /// <summary>Re-request the current theme to resync instantly.</summary>
    Task RefreshThemeAsync();
}

namespace NurAks.Core.Interop;

/// <summary>
/// Information about a display monitor.
/// </summary>
public class MonitorInfo
{
    /// <summary>Monitor handle.</summary>
    public IntPtr Handle { get; set; }

    /// <summary>Monitor bounds in screen coordinates.</summary>
    public Win32.RECT Bounds { get; set; }

    /// <summary>Work area (excluding taskbar).</summary>
    public Win32.RECT WorkArea { get; set; }

    /// <summary>Whether this is the primary monitor.</summary>
    public bool IsPrimary { get; set; }

    /// <summary>DPI X scale factor.</summary>
    public uint DpiX { get; set; }

    /// <summary>DPI Y scale factor.</summary>
    public uint DpiY { get; set; }

    /// <summary>DPI scale factor (96 DPI = 1.0).</summary>
    public float ScaleFactor => DpiX / 96f;

    /// <summary>Monitor width in pixels.</summary>
    public int Width => Bounds.Width;

    /// <summary>Monitor height in pixels.</summary>
    public int Height => Bounds.Height;

    public override string ToString() =>
        $"Monitor [{Width}x{Height}] DPI:{DpiX} Scale:{ScaleFactor:F2}x Primary:{IsPrimary}";
}

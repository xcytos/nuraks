namespace NurAks.Common.Models;

/// <summary>
/// Snapshot of the current hardware theme, pushed by the Hardware Context Runtime.
/// </summary>
public sealed class HardwareThemeData
{
    public string Effect { get; set; } = "Static";
    public string Accent { get; set; } = "#000000";
    public int R { get; set; }
    public int G { get; set; }
    public int B { get; set; }
    public float Brightness { get; set; } = 1.0f;
    public float Speed { get; set; } = 6.0f;
    public string Provider { get; set; } = "None";
    public string Quality { get; set; } = "Unavailable";
    public DateTime Timestamp { get; set; }

    /// <summary>Accent color as (R, G, B) using R/G/B fields, falling back to the hex Accent string.</summary>
    public (byte R, byte G, byte B) GetAccentRgb()
    {
        if (R >= 0 && G >= 0 && B >= 0 && (R > 0 || G > 0 || B > 0))
        {
            return ((byte)Math.Clamp(R, 0, 255), (byte)Math.Clamp(G, 0, 255), (byte)Math.Clamp(B, 0, 255));
        }

        var hex = Accent.TrimStart('#');
        if (hex.Length == 6 &&
            byte.TryParse(hex.Substring(0, 2), System.Globalization.NumberStyles.HexNumber, null, out byte r) &&
            byte.TryParse(hex.Substring(2, 2), System.Globalization.NumberStyles.HexNumber, null, out byte g) &&
            byte.TryParse(hex.Substring(4, 2), System.Globalization.NumberStyles.HexNumber, null, out byte b))
        {
            return (r, g, b);
        }

        return (255, 255, 255);
    }
}

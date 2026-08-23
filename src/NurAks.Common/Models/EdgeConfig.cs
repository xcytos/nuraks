using NurAks.Common.Enums;

namespace NurAks.Common.Models;

/// <summary>
/// Configuration for a single edge (Top, Bottom, Left, Right).
/// </summary>
public class EdgeConfig
{
    /// <summary>Whether this edge is enabled.</summary>
    public bool IsEnabled { get; set; } = false;

    /// <summary>Visual style for this edge.</summary>
    public EdgeStyle Style { get; set; } = EdgeStyle.Solid;

    /// <summary>Primary color (R, G, B).</summary>
    public byte Red { get; set; } = 255;

    /// <summary>Primary color (G).</summary>
    public byte Green { get; set; } = 255;

    /// <summary>Primary color (B).</summary>
    public byte Blue { get; set; } = 255;

    /// <summary>Optional gradient id (empty = solid color).</summary>
    public string GradientId { get; set; } = string.Empty;

    /// <summary>Edge thickness in pixels (1-100).</summary>
    public int Thickness { get; set; } = 5;

    /// <summary>Edge opacity (0-100).</summary>
    public int Opacity { get; set; } = 100;

    /// <summary>Corner treatment style.</summary>
    public CornerStyle Corner { get; set; } = CornerStyle.Sharp;

    /// <summary>Distance the edge color fades from the screen edge (0-100, 0 = sharp).</summary>
    public int Falloff { get; set; } = 0;

    /// <summary>Softness of the falloff gradient and edge boundary (0-100).</summary>
    public int Softness { get; set; } = 0;

    /// <summary>Gaussian blur radius in pixels (0-100).</summary>
    public int BlurRadius { get; set; } = 0;

    /// <summary>Distance to push the rendered pattern outward past the physical
    /// screen edge in pixels (0-100, 0 = flush with the edge). A positive value
    /// moves the near-edge pattern content off-display.</summary>
    public int Offset { get; set; } = 0;

    /// <summary>Compositing blend mode for this edge.</summary>
    public Enums.BlendMode BlendMode { get; set; } = Enums.BlendMode.Normal;

    /// <summary>Animation type for this edge.</summary>
    public AnimationType Animation { get; set; } = AnimationType.Static;

    /// <summary>Animation speed multiplier (0.1-10.0).</summary>
    public float AnimationSpeed { get; set; } = 1.0f;

    /// <summary>Animation intensity for breathing (0-100).</summary>
    public int AnimationIntensity { get; set; } = 50;

    /// <summary>Get color as RGB tuple.</summary>
    public (byte R, byte G, byte B) GetColor() => (Red, Green, Blue);

    /// <summary>Set color from RGB values.</summary>
    public void SetColor(byte r, byte g, byte b)
    {
        Red = r;
        Green = g;
        Blue = b;
    }

    /// <summary>Set color from hex string (#RRGGBB).</summary>
    public bool SetColorFromHex(string hex)
    {
        hex = hex.TrimStart('#');
        if (hex.Length == 6)
        {
            try
            {
                Red = Convert.ToByte(hex.Substring(0, 2), 16);
                Green = Convert.ToByte(hex.Substring(2, 2), 16);
                Blue = Convert.ToByte(hex.Substring(4, 2), 16);
                return true;
            }
            catch (FormatException)
            {
                return false;
            }
        }
        return false;
    }

    /// <summary>Get color as hex string.</summary>
    public string GetColorAsHex() => $"#{Red:X2}{Green:X2}{Blue:X2}";

    /// <summary>Get opacity as float (0.0-1.0).</summary>
    public float GetOpacityFloat() => Opacity / 100f;
}

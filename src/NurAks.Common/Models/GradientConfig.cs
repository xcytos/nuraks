namespace NurAks.Common.Models;

/// <summary>
/// A reusable color gradient (1 primary + up to 2 secondary colors).
/// Can be assigned to edges for gradient edge lighting.
/// </summary>
public class GradientConfig
{
    /// <summary>Unique identifier.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Display name.</summary>
    public string Name { get; set; } = "New Gradient";

    /// <summary>Gradient color stops (2-3: primary first, then secondary).</summary>
    public List<GradientStop> Stops { get; set; } = new();

    /// <summary>Get primary color.</summary>
    public GradientStop? Primary => Stops.Count > 0 ? Stops[0] : null;

    /// <summary>Get secondary colors (after primary).</summary>
    public IEnumerable<GradientStop> Secondary => Stops.Count > 1 ? Stops.Skip(1) : Enumerable.Empty<GradientStop>();

    /// <summary>Clone this gradient.</summary>
    public GradientConfig Clone()
    {
        return new GradientConfig
        {
            Id = Id,
            Name = Name,
            Stops = Stops.Select(s => new GradientStop
            {
                Red = s.Red,
                Green = s.Green,
                Blue = s.Blue,
                Offset = s.Offset
            }).ToList()
        };
    }
}

/// <summary>
/// A single color stop within a gradient.
/// </summary>
public class GradientStop
{
    /// <summary>Red channel.</summary>
    public byte Red { get; set; } = 255;

    /// <summary>Green channel.</summary>
    public byte Green { get; set; } = 255;

    /// <summary>Blue channel.</summary>
    public byte Blue { get; set; } = 255;

    /// <summary>Position along the gradient (0.0-1.0).</summary>
    public float Offset { get; set; }

    /// <summary>Get color as hex string.</summary>
    public string GetColorAsHex() => $"#{Red:X2}{Green:X2}{Blue:X2}";
}

namespace NurAks.Common.Models;

/// <summary>
/// Stored slider values for a specific procedural pattern.
/// </summary>
public class PatternPreset
{
    public int Thickness { get; set; } = 5;
    public int Opacity { get; set; } = 100;
    public int Falloff { get; set; } = 40;
    public int Softness { get; set; } = 0;
    public int BlurRadius { get; set; } = 0;
}

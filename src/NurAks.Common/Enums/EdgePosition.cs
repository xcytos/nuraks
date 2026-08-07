namespace NurAks.Common.Enums;

/// <summary>
/// Position of an edge on the display.
/// </summary>
[Flags]
public enum EdgePosition
{
    None = 0,
    Top = 1,
    Bottom = 2,
    Left = 4,
    Right = 8,
    All = Top | Bottom | Left | Right,
    Horizontal = Left | Right,
    Vertical = Top | Bottom
}

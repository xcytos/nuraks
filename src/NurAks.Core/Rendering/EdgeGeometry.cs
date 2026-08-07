namespace NurAks.Core.Rendering;

/// <summary>
/// Calculates edge rectangles for rendering.
/// </summary>
public static class EdgeGeometry
{
    /// <summary>Get rectangle for a specific edge.</summary>
    public static EdgeRect GetEdgeRect(EdgePosition edge, float screenWidth, float screenHeight, float thickness)
    {
        return edge switch
        {
            EdgePosition.Top => new EdgeRect
            {
                X = 0,
                Y = 0,
                Width = screenWidth,
                Height = thickness
            },
            EdgePosition.Bottom => new EdgeRect
            {
                X = 0,
                Y = screenHeight - thickness,
                Width = screenWidth,
                Height = thickness
            },
            EdgePosition.Left => new EdgeRect
            {
                X = 0,
                Y = 0,
                Width = thickness,
                Height = screenHeight
            },
            EdgePosition.Right => new EdgeRect
            {
                X = screenWidth - thickness,
                Y = 0,
                Width = thickness,
                Height = screenHeight
            },
            _ => default
        };
    }

    /// <summary>Get all edge rectangles.</summary>
    public static Dictionary<EdgePosition, EdgeRect> GetAllEdges(float screenWidth, float screenHeight, float thickness)
    {
        return new Dictionary<EdgePosition, EdgeRect>
        {
            [EdgePosition.Top] = GetEdgeRect(EdgePosition.Top, screenWidth, screenHeight, thickness),
            [EdgePosition.Bottom] = GetEdgeRect(EdgePosition.Bottom, screenWidth, screenHeight, thickness),
            [EdgePosition.Left] = GetEdgeRect(EdgePosition.Left, screenWidth, screenHeight, thickness),
            [EdgePosition.Right] = GetEdgeRect(EdgePosition.Right, screenWidth, screenHeight, thickness)
        };
    }

    /// <summary>Scale edge rect by DPI factor.</summary>
    public static EdgeRect Scale(EdgeRect rect, float scale)
    {
        return new EdgeRect
        {
            X = rect.X * scale,
            Y = rect.Y * scale,
            Width = rect.Width * scale,
            Height = rect.Height * scale
        };
    }
}

/// <summary>Edge position flags.</summary>
[Flags]
public enum EdgePosition
{
    None = 0,
    Top = 1,
    Bottom = 2,
    Left = 4,
    Right = 8,
    All = Top | Bottom | Left | Right
}

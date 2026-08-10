using NurAks.Common.Enums;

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

    /// <summary>Compute normalized UV for a point relative to an edge, given the total extent (thickness + falloff).</summary>
    public static EdgeUV GetNormalizedUV(EdgePosition edge, EdgeRect rect, float pointX, float pointY, float totalExtent)
    {
        bool horizontal = edge is EdgePosition.Top or EdgePosition.Bottom;
        float edgeLength = horizontal ? rect.Width : rect.Height;

        if (edgeLength <= 0 || totalExtent <= 0)
            return new EdgeUV();

        float u, v;

        if (horizontal)
        {
            u = (pointX - rect.X) / edgeLength;

            if (edge == EdgePosition.Top)
                v = (pointY - rect.Y) / totalExtent;
            else
                v = (rect.Y + rect.Height - pointY) / totalExtent;
        }
        else
        {
            u = (pointY - rect.Y) / edgeLength;

            if (edge == EdgePosition.Left)
                v = (pointX - rect.X) / totalExtent;
            else
                v = (rect.X + rect.Width - pointX) / totalExtent;
        }

        return new EdgeUV { U = Math.Clamp(u, 0f, 1f), V = Math.Clamp(v, 0f, 1f) };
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

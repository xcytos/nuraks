using NurAks.Common.Enums;
using System.Numerics;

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
            _ => throw new ArgumentOutOfRangeException(nameof(edge), $"Unknown edge position: {edge}")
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
    // Note: Scale transforms both position and size for DPI scaling.
    // Caller should offset separately if needed.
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

    /// <summary>
    /// Compute the expanded edge-zone rectangle (edge line + falloff extent).
    /// This is the region where the edge glow is visible; v=0 lies along the
    /// physical screen edge, v=1 at the far (inward) boundary.
    /// </summary>
    public static EdgeRect GetEdgeZone(EdgePosition edge, EdgeRect edgeRect, float totalExtent)
    {
        return edge switch
        {
            EdgePosition.Top => new EdgeRect { X = 0, Y = 0, Width = edgeRect.Width, Height = totalExtent },
            EdgePosition.Bottom => new EdgeRect { X = 0, Y = edgeRect.Y + edgeRect.Height - totalExtent, Width = edgeRect.Width, Height = totalExtent },
            EdgePosition.Left => new EdgeRect { X = 0, Y = 0, Width = totalExtent, Height = edgeRect.Height },
            EdgePosition.Right => new EdgeRect { X = edgeRect.X + edgeRect.Width - totalExtent, Y = 0, Width = totalExtent, Height = edgeRect.Height },
            _ => edgeRect
        };
    }

    /// <summary>
    /// Compute the UV transform (scale + offset + swap) that maps the shader's
    /// SV_POSITION coordinates (relative to the edge-zone top-left) into
    /// edge-local (U,V) space.
    ///
    ///   U = position along the edge (0..1)
    ///   V = distance from the screen edge (0 at edge, 1 at max extent)
    ///
    /// The shader receives uvScale and uvOffset and applies:
    ///   uv = (pos.xy + uvOffset) * uvScale
    ///   u = uvSwap ? uv.y : uv.x
    ///   v = uvSwap ? uv.x : uv.y
    /// </summary>
    public static (Vector2 Scale, Vector2 Offset, float Swap) GetUVTransform(
        EdgePosition edge, float edgeLength, float totalExtent)
    {
        switch (edge)
        {
            case EdgePosition.Top:
                return (new Vector2(1f / edgeLength, 1f / totalExtent), Vector2.Zero, 0f);

            case EdgePosition.Bottom:
                // Zone-local: v=0 at pos.y = totalExtent (screen edge), v=1 at pos.y = 0.
                return (new Vector2(1f / edgeLength, -1f / totalExtent),
                    new Vector2(0, -totalExtent), 0f);

            case EdgePosition.Left:
                // Edge runs vertically; U along Y, V along X.
                return (new Vector2(1f / totalExtent, 1f / edgeLength), Vector2.Zero, 1f);

            case EdgePosition.Right:
                // Zone-local: v=0 at pos.x = totalExtent (screen edge), v=1 at pos.x = 0.
                return (new Vector2(-1f / totalExtent, 1f / edgeLength),
                    new Vector2(-totalExtent, 0), 1f);

            default:
                return (new Vector2(1f / edgeLength, 1f / totalExtent), Vector2.Zero, 0f);
        }
    }
}

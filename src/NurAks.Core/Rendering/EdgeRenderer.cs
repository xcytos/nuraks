using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Geometry;
using NurAks.Common.Enums;
using NurAks.Common.Models;
using System.Numerics;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

public class EdgeRenderer : IDisposable
{
    private bool _disposed;

    public void DrawSolid(CanvasDrawingSession ds, EdgeRect edge, Color color, float opacity, float thickness)
    {
        using var brush = new CanvasSolidColorBrush(ds, WithOpacity(color, opacity));
        ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, brush);
    }

    public void DrawBorder(CanvasDrawingSession ds, EdgeRect edge, Color color, float opacity, float thickness)
    {
        using var brush = new CanvasSolidColorBrush(ds, WithOpacity(color, opacity));
        using var geometry = CanvasGeometry.CreateRectangle(ds, new Windows.Foundation.Rect(edge.X, edge.Y, edge.Width, edge.Height));
        ds.DrawGeometry(geometry, brush, thickness);
    }

    public void DrawGlow(CanvasDrawingSession ds, EdgeRect edge, Color color, float opacity, float thickness, float blurRadius)
    {
        using var brush = new CanvasSolidColorBrush(ds, WithOpacity(color, opacity * 0.5f));
        var glowThickness = thickness * 2;
        var glowOffset = thickness / 2;
        ds.FillRectangle(
            edge.X - glowOffset,
            edge.Y - glowOffset,
            edge.Width + glowThickness,
            edge.Height + glowThickness,
            brush);

        using var coreBrush = new CanvasSolidColorBrush(ds, WithOpacity(color, opacity));
        ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, coreBrush);
    }

    public void DrawAmbient(CanvasDrawingSession ds, EdgeRect edge, Color color, float opacity, float thickness)
    {
        var alpha = (byte)(255 * opacity * 0.3f);
        using var brush = new CanvasSolidColorBrush(ds, Color.FromArgb(alpha, color.R, color.G, color.B));
        var ambientThickness = thickness * 3;
        var ambientOffset = thickness;
        ds.FillRectangle(
            edge.X - ambientOffset,
            edge.Y - ambientOffset,
            edge.Width + ambientThickness,
            edge.Height + ambientThickness,
            brush);
    }

    /// <summary>Render an edge using a gradient (linear along the edge axis).</summary>
    public void DrawGradientEdge(
        CanvasDrawingSession ds,
        EdgeRect edge,
        EdgePosition position,
        GradientConfig gradient,
        EdgeStyle style,
        float thickness,
        float opacity)
    {
        bool horizontal = position is EdgePosition.Top or EdgePosition.Bottom;
        var stops = gradient.Stops
            .Select(s => new CanvasGradientStop(
                Math.Clamp(s.Offset, 0f, 1f),
                WithOpacity(Color.FromArgb(255, s.Red, s.Green, s.Blue), opacity)))
            .ToArray();

        if (stops.Length == 0) return;

        using var brush = new CanvasLinearGradientBrush(ds, stops);
        if (horizontal)
        {
            brush.StartPoint = new Vector2(edge.X, edge.Y);
            brush.EndPoint = new Vector2(edge.X + edge.Width, edge.Y);
        }
        else
        {
            brush.StartPoint = new Vector2(edge.X, edge.Y);
            brush.EndPoint = new Vector2(edge.X, edge.Y + edge.Height);
        }

        switch (style)
        {
            case EdgeStyle.Border:
                using (var geometry = CanvasGeometry.CreateRectangle(ds, new Windows.Foundation.Rect(edge.X, edge.Y, edge.Width, edge.Height)))
                {
                    ds.DrawGeometry(geometry, brush, thickness);
                }
                break;

            case EdgeStyle.Glow:
                ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, brush);
                break;

            default:
                ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, brush);
                break;
        }
    }

    private static Color WithOpacity(Color color, float opacity)
    {
        int alpha = (int)(255 * Math.Clamp(opacity, 0f, 1f));
        return Color.FromArgb((byte)alpha, color.R, color.G, color.B);
    }

    public void DrawWithCorners(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness, CornerStyle corner)
    {
        using var brush = new CanvasSolidColorBrush(ds, color);

        switch (corner)
        {
            case CornerStyle.Sharp:
                ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, brush);
                break;

            case CornerStyle.Rounded:
                var radius = thickness;
                using (var geometry = CanvasGeometry.CreateRoundedRectangle(ds, edge.X, edge.Y, edge.Width, edge.Height, radius, radius))
                {
                    ds.FillGeometry(geometry, brush);
                }
                break;

            case CornerStyle.Bevel:
                using (var path = new CanvasPathBuilder(ds))
                {
                    var bevel = thickness * 0.7f;
                    path.BeginFigure(new Vector2(edge.X + bevel, edge.Y));
                    path.AddLine(new Vector2(edge.X + edge.Width - bevel, edge.Y));
                    path.AddLine(new Vector2(edge.X + edge.Width, edge.Y + bevel));
                    path.AddLine(new Vector2(edge.X + edge.Width, edge.Y + edge.Height - bevel));
                    path.AddLine(new Vector2(edge.X + edge.Width - bevel, edge.Y + edge.Height));
                    path.AddLine(new Vector2(edge.X + bevel, edge.Y + edge.Height));
                    path.AddLine(new Vector2(edge.X, edge.Y + edge.Height - bevel));
                    path.AddLine(new Vector2(edge.X, edge.Y + bevel));
                    path.EndFigure(CanvasFigureLoop.Closed);
                    using var geometry = CanvasGeometry.CreatePath(path);
                    ds.FillGeometry(geometry, brush);
                }
                break;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
        }
    }

    ~EdgeRenderer() => Dispose(false);
}

public struct EdgeRect
{
    public float X;
    public float Y;
    public float Width;
    public float Height;
}

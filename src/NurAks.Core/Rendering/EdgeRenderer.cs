using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Geometry;
using NurAks.Common.Enums;
using System.Numerics;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

public class EdgeRenderer : IDisposable
{
    private bool _disposed;

    public void DrawSolid(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness)
    {
        using var brush = new CanvasSolidColorBrush(ds, color);
        ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, brush);
    }

    public void DrawBorder(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness)
    {
        using var brush = new CanvasSolidColorBrush(ds, color);
        using var geometry = CanvasGeometry.CreateRectangle(ds, new Windows.Foundation.Rect(edge.X, edge.Y, edge.Width, edge.Height));
        ds.DrawGeometry(geometry, brush, thickness);
    }

    public void DrawGlow(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness, float blurRadius)
    {
        using var brush = new CanvasSolidColorBrush(ds, Color.FromArgb(128, color.R, color.G, color.B));
        var glowThickness = thickness * 2;
        var glowOffset = thickness / 2;
        ds.FillRectangle(
            edge.X - glowOffset,
            edge.Y - glowOffset,
            edge.Width + glowThickness,
            edge.Height + glowThickness,
            brush);
    }

    public void DrawAmbient(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness, float opacity)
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

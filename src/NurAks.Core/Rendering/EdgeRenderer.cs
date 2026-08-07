using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Brushes;
using Windows.UI;

namespace NurAks.Core.Rendering;

/// <summary>
/// Renders edge lighting effects on the canvas.
/// </summary>
public class EdgeRenderer : IDisposable
{
    private bool _disposed;

    /// <summary>Draw a solid edge.</summary>
    public void DrawSolid(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness)
    {
        using var brush = new CanvasSolidColorBrush(ds, color);
        ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height);
    }

    /// <summary>Draw a border edge (thin line).</summary>
    public void DrawBorder(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness)
    {
        using var brush = new CanvasSolidColorBrush(ds, color);
        using var geometry = CanvasGeometry.CreateRectangle(ds, edge.X, edge.Y, edge.Width, edge.Height);
        ds.DrawGeometry(geometry, brush, thickness);
    }

    /// <summary>Draw a glow edge (blurred effect).</summary>
    public void DrawGlow(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness, float blurRadius)
    {
        using var brush = new CanvasSolidColorBrush(ds, Color.FromArgb(128, color.R, color.G, color.B));

        var glowThickness = thickness * 2;
        var glowOffset = thickness / 2;

        ds.FillRectangle(
            edge.X - glowOffset,
            edge.Y - glowOffset,
            edge.Width + glowThickness,
            edge.Height + glowThickness);

        if (blurRadius > 0)
        {
            using var effect = new GaussianBlurEffect
            {
                Source = GetRenderTarget(ds, edge, glowThickness),
                BlurAmount = blurRadius,
                Optimization = EffectOptimization.Speed
            };

            ds.DrawImage(effect, edge.X - glowOffset, edge.Y - glowOffset);
        }
    }

    /// <summary>Draw an ambient edge (subtle, low opacity).</summary>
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
            edge.Height + ambientThickness);
    }

    private CanvasRenderTarget GetRenderTarget(CanvasDrawingSession ds, EdgeRect edge, float extraSize)
    {
        var target = new CanvasRenderTarget(ds, edge.Width + extraSize * 2, edge.Height + extraSize * 2);
        using var targetDs = target.CreateDrawingSession();
        targetDs.Clear(Colors.Transparent);

        using var brush = new CanvasSolidColorBrush(targetDs, Colors.White);
        targetDs.FillRectangle(extraSize, extraSize, edge.Width, edge.Height);

        return target;
    }

    /// <summary>Draw edge with corner styles.</summary>
    public void DrawWithCorners(CanvasDrawingSession ds, EdgeRect edge, Color color, float thickness, CornerStyle corner)
    {
        using var brush = new CanvasSolidColorBrush(ds, color);

        switch (corner)
        {
            case CornerStyle.Sharp:
                ds.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height);
                break;

            case CornerStyle.Rounded:
                var radius = thickness;
                using (var path = new CanvasPathBuilder(ds))
                {
                    path.AddRoundedRectangle(edge.X, edge.Y, edge.Width, edge.Height, radius, radius);
                    ds.FillPath(path, brush);
                }
                break;

            case CornerStyle.Bevel:
                using (var path = new CanvasPathBuilder(ds))
                {
                    var bevel = thickness * 0.7f;
                    path.BeginFigure(edge.X + bevel, edge.Y);
                    path.AddLine(edge.X + edge.Width - bevel, edge.Y);
                    path.AddLine(edge.X + edge.Width, edge.Y + bevel);
                    path.AddLine(edge.X + edge.Width, edge.Y + edge.Height - bevel);
                    path.AddLine(edge.X + edge.Width - bevel, edge.Y + edge.Height);
                    path.AddLine(edge.X + bevel, edge.Y + edge.Height);
                    path.AddLine(edge.X, edge.Y + edge.Height - bevel);
                    path.AddLine(edge.X, edge.Y + bevel);
                    path.EndFigure(CanvasFigureLoop.Closed);
                    ds.FillPath(path, brush);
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

    ~EdgeRenderer()
    {
        Dispose(false);
    }
}

/// <summary>Rectangle representing an edge area.</summary>
public struct EdgeRect
{
    public float X;
    public float Y;
    public float Width;
    public float Height;
}

/// <summary>Corner style for edges.</summary>
public enum CornerStyle
{
    Sharp,
    Rounded,
    Bevel
}

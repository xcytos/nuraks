using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using NurAks.Common.Enums;
using NurAks.Common.Models;
using System.Numerics;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

public class EdgeRenderer : IDisposable
{
    private bool _disposed;

    public void DrawSolid(CanvasDrawingSession ds, EdgeRect edge, EdgePosition pos, Color color, float opacity, float thickness,
        int falloff, int softness, int blurRadius, BlendMode blendMode)
    {
        DrawStyled(ds, edge, pos, blurRadius, softness, falloff, blendMode, (d, r, p) =>
        {
            float totalExpand = thickness + Remap(falloff, 0, 100, 0, thickness * 4);
            var (expanded, s, e) = GetFalloffExtents(r, p, totalExpand, thickness);
            using var brush = CreateFalloffBrush(d, s, e, color, opacity, softness);
            d.FillRectangle(expanded.X, expanded.Y, expanded.Width, expanded.Height, brush);
        });
    }

    public void DrawBorder(CanvasDrawingSession ds, EdgeRect edge, EdgePosition pos, Color color, float opacity, float thickness,
        int falloff, int softness, int blurRadius, BlendMode blendMode)
    {
        DrawStyled(ds, edge, pos, blurRadius, softness, falloff, blendMode, (d, r, p) =>
        {
            if (falloff > 0 || softness > 0)
            {
                float totalExpand = thickness + Remap(falloff, 0, 100, 0, thickness * 4);
                var (expanded, s, e) = GetFalloffExtents(r, p, totalExpand, thickness);
                using var falloffBrush = CreateFalloffBrush(d, s, e, color, opacity, softness);
                d.FillRectangle(expanded.X, expanded.Y, expanded.Width, expanded.Height, falloffBrush);
            }
            using var brush = new CanvasSolidColorBrush(d, WithOpacity(color, opacity));
            using var geometry = CanvasGeometry.CreateRectangle(d, new Windows.Foundation.Rect(r.X, r.Y, r.Width, r.Height));
            d.DrawGeometry(geometry, brush, thickness);
        });
    }

    public void DrawGlow(CanvasDrawingSession ds, EdgeRect edge, EdgePosition pos, Color color, float opacity, float thickness,
        int blurRadius, int falloff, int softness, BlendMode blendMode)
    {
        DrawStyled(ds, edge, pos, blurRadius, softness, falloff, blendMode, (d, r, p) =>
        {
            float expand = thickness + Remap(falloff, 0, 100, 0, thickness * 6);
            var (outer, s, e) = GetFalloffExtents(r, p, expand, thickness);
            using var outerBrush = CreateFalloffBrush(d, s, e, color, opacity * 0.5f, softness);
            d.FillRectangle(outer.X, outer.Y, outer.Width, outer.Height, outerBrush);

            using var coreBrush = new CanvasSolidColorBrush(d, WithOpacity(color, opacity));
            d.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, coreBrush);
        });
    }

    public void DrawAmbient(CanvasDrawingSession ds, EdgeRect edge, EdgePosition pos, Color color, float opacity, float thickness,
        int falloff, int softness, int blurRadius, BlendMode blendMode)
    {
        DrawStyled(ds, edge, pos, blurRadius, softness, falloff, blendMode, (d, r, p) =>
        {
            float expand = thickness + Remap(falloff, 0, 100, 0, thickness * 6);
            var (expanded, s, e) = GetFalloffExtents(r, p, expand, thickness);
            using var brush = CreateFalloffBrush(d, s, e, color, opacity * 0.3f, softness);
            d.FillRectangle(expanded.X, expanded.Y, expanded.Width, expanded.Height, brush);
        });
    }

    public void DrawGradientEdge(
        CanvasDrawingSession ds,
        EdgeRect edge,
        EdgePosition position,
        GradientConfig gradient,
        EdgeStyle style,
        float thickness,
        float opacity,
        int falloff, int softness, int blurRadius, BlendMode blendMode)
    {
        bool horizontal = position is EdgePosition.Top or EdgePosition.Bottom;
        var stops = gradient.Stops
            .Select(s => new CanvasGradientStop(
                Math.Clamp(s.Offset, 0f, 1f),
                WithOpacity(Color.FromArgb(255, s.Red, s.Green, s.Blue), opacity)))
            .ToArray();

        if (stops.Length == 0) return;

        ds.Blend = MapBlendMode(blendMode);

        if (horizontal)
        {
            DrawStyled(ds, edge, position, blurRadius, softness, falloff, blendMode, (d, r, p) =>
            {
                using var brush = new CanvasLinearGradientBrush(d, stops)
                {
                    StartPoint = new Vector2(edge.X, edge.Y),
                    EndPoint = new Vector2(edge.X + edge.Width, edge.Y)
                };
                if (style == EdgeStyle.Border)
                {
                    using var geometry = CanvasGeometry.CreateRectangle(d, new Windows.Foundation.Rect(edge.X, edge.Y, edge.Width, edge.Height));
                    d.DrawGeometry(geometry, brush, thickness);
                }
                else
                {
                    d.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, brush);
                }
            });
        }
        else
        {
            DrawStyled(ds, edge, position, blurRadius, softness, falloff, blendMode, (d, r, p) =>
            {
                using var brush = new CanvasLinearGradientBrush(d, stops)
                {
                    StartPoint = new Vector2(edge.X, edge.Y),
                    EndPoint = new Vector2(edge.X, edge.Y + edge.Height)
                };
                if (style == EdgeStyle.Border)
                {
                    using var geometry = CanvasGeometry.CreateRectangle(d, new Windows.Foundation.Rect(edge.X, edge.Y, edge.Width, edge.Height));
                    d.DrawGeometry(geometry, brush, thickness);
                }
                else
                {
                    d.FillRectangle(edge.X, edge.Y, edge.Width, edge.Height, brush);
                }
            });
        }
    }

    private static void DrawStyled(CanvasDrawingSession ds, EdgeRect edge, EdgePosition pos,
        int blurRadius, int softness, int falloff, BlendMode blendMode,
        Action<CanvasDrawingSession, EdgeRect, EdgePosition> drawCore)
    {
        ds.Blend = MapBlendMode(blendMode);
        float blur = GetBlurAmount(blurRadius, softness);
        if (blur > 0)
        {
            using var cmdList = new CanvasCommandList(ds);
            using (var clds = cmdList.CreateDrawingSession())
            {
                clds.Blend = CanvasBlend.SourceOver;
                drawCore(clds, edge, pos);
            }
            using var effect = new GaussianBlurEffect
            {
                Source = cmdList,
                BlurAmount = blur
            };
            ds.DrawImage(effect);
        }
        else
        {
            drawCore(ds, edge, pos);
        }
    }

    private static float GetBlurAmount(int blurRadius, int softness)
    {
        float b = blurRadius + (softness / 100f) * 20f;
        return Math.Clamp(b, 0, 120);
    }

    private static float Remap(int value, int inMin, int inMax, float outMin, float outMax)
    {
        return outMin + (value - inMin) / (float)(inMax - inMin) * (outMax - outMin);
    }

    private static (EdgeRect Rect, Vector2 Start, Vector2 End) GetFalloffExtents(
        EdgeRect edge, EdgePosition pos, float totalExpand, float thickness)
    {
        var r = edge;
        Vector2 start, end;

        switch (pos)
        {
            case EdgePosition.Top:
                r.Y = edge.Y;
                r.Height = totalExpand;
                start = new Vector2(0, 0);
                end = new Vector2(0, totalExpand);
                break;
            case EdgePosition.Bottom:
                r.Y = edge.Y + edge.Height - totalExpand;
                r.Height = totalExpand;
                start = new Vector2(0, totalExpand);
                end = new Vector2(0, 0);
                break;
            case EdgePosition.Left:
                r.X = edge.X;
                r.Width = totalExpand;
                start = new Vector2(0, 0);
                end = new Vector2(totalExpand, 0);
                break;
            case EdgePosition.Right:
                r.X = edge.X + edge.Width - totalExpand;
                r.Width = totalExpand;
                start = new Vector2(totalExpand, 0);
                end = new Vector2(0, 0);
                break;
            default:
                start = new Vector2(0, 0);
                end = new Vector2(0, 0);
                break;
        }

        return (r, start, end);
    }

    private static CanvasLinearGradientBrush CreateFalloffBrush(
        CanvasDrawingSession ds, Vector2 start, Vector2 end, Color color, float opacity, int softness)
    {
        float holdFraction = 1f - (softness / 100f);
        var solid = WithOpacity(color, opacity);
        var clear = WithOpacity(color, 0);
        var stops = new[]
        {
            new CanvasGradientStop(0, solid),
            new CanvasGradientStop(holdFraction, solid),
            new CanvasGradientStop(1, clear)
        };

        return new CanvasLinearGradientBrush(ds, stops)
        {
            StartPoint = start,
            EndPoint = end
        };
    }

    private static CanvasBlend MapBlendMode(BlendMode mode) => mode switch
    {
        BlendMode.Multiply => CanvasBlend.Min,
        BlendMode.Screen => CanvasBlend.Add,
        BlendMode.Overlay => CanvasBlend.SourceOver,
        BlendMode.Add => CanvasBlend.Add,
        _ => CanvasBlend.SourceOver
    };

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

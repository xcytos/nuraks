using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using NurAks.Common.Enums;
using NurAks.Common.Interfaces;
using System.Numerics;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

/// <summary>
/// Renders an IPattern into a CanvasCommandList suitable for compositing
/// through the existing blur/blend pipeline.
///
/// Current backend: Win2D gradient brushes. HLSL PixelShaderEffect support
/// requires build-time fxc compilation and will be added when the HLSL
/// pipeline is established.
/// </summary>
public static class PatternRenderer
{
    /// <summary>
    /// Render the pattern into a command list sized (edgeLength x totalExtent)
    /// for horizontal edges or (totalExtent x edgeLength) for vertical edges.
    /// </summary>
    public static CanvasCommandList Render(
        CanvasDrawingSession parentDs,
        IPattern pattern,
        EdgeRect edge,
        EdgePosition pos,
        PatternContext ctx)
    {
        float totalExtent = ctx.TotalExtent;
        if (totalExtent <= 0)
            totalExtent = edge.Width > edge.Height ? edge.Height : edge.Width;

        bool horizontal = pos is EdgePosition.Top or EdgePosition.Bottom;
        float edgeLength = horizontal ? edge.Width : edge.Height;
        float w = horizontal ? edgeLength : totalExtent;
        float h = horizontal ? totalExtent : edgeLength;

        var cmdList = new CanvasCommandList(parentDs);
        using (var clds = cmdList.CreateDrawingSession())
        {
            clds.Clear(Color.FromArgb(0, 0, 0, 0));

            var rb = ctx.R;
            var gb = ctx.G;
            var bb = ctx.B;
            var opacity = ctx.Opacity;

            var uniforms = pattern.GetUniforms(ctx);
            float exponent = 2.0f;
            if (uniforms.TryGetValue("exponent", out var exp))
                exponent = exp;
            float falloffCurve = 0.5f;
            if (uniforms.TryGetValue("falloff", out var fc))
                falloffCurve = fc;

            // Build gradient stops along V (distance from edge):
            // 0.0 = at screen edge (full intensity)
            // 1.0 = at totalExtent (fully transparent)
            int stopCount = 8;
            var stops = new CanvasGradientStop[stopCount];
            for (int i = 0; i < stopCount; i++)
            {
                float t = (float)i / (stopCount - 1);
                float glow = (float)Math.Pow(1.0 - t, exponent);
                float intensity = glow * ctx.Intensity;
                byte alpha = (byte)(255 * intensity * opacity);

                stops[i] = new CanvasGradientStop(
                    t,
                    Color.FromArgb(alpha, rb, gb, bb));
            }

            using var brush = new CanvasLinearGradientBrush(clds, stops);

            if (horizontal)
            {
                brush.StartPoint = new Vector2(0, 0);
                brush.EndPoint = new Vector2(0, h);
            }
            else
            {
                brush.StartPoint = new Vector2(0, 0);
                brush.EndPoint = new Vector2(w, 0);
            }

            clds.FillRectangle(0, 0, w, h, brush);
        }

        return cmdList;
    }

    public static (float Width, float Height) GetPatternSize(EdgeRect edge, EdgePosition pos, float totalExtent)
    {
        bool horizontal = pos is EdgePosition.Top or EdgePosition.Bottom;
        float edgeLength = horizontal ? edge.Width : edge.Height;
        return horizontal ? (edgeLength, totalExtent) : (totalExtent, edgeLength);
    }
}

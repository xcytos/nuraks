using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;
using NurAks.Common.Enums;
using NurAks.Common.Interfaces;
using System.Numerics;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

/// <summary>
/// Renders an IPattern into a CanvasCommandList suitable for compositing
/// through the existing blur/blend pipeline.
///
/// Current backend: Win2D gradient brushes, with optional PixelShaderEffect
/// for patterns that provide pre-compiled HLSL bytecode (.cso).
/// </summary>
public static class PatternRenderer
{
    private static readonly Dictionary<string, PixelShaderEffect> _shaderCache = new();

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

            // Try HLSL path first — load compiled shader for this pattern
            var shader = TryGetCompiledShader(pattern);
            if (shader != null)
            {
                RenderHlsl(clds, shader, pattern, ctx, totalExtent, horizontal, edgeLength);
            }
            else
            {
                RenderGradient(clds, pattern, ctx, totalExtent, horizontal);
            }
        }

        return cmdList;
    }

    private static void RenderGradient(
        CanvasDrawingSession ds,
        IPattern pattern,
        PatternContext ctx,
        float totalExtent,
        bool horizontal)
    {
        float w = horizontal ? 1 : totalExtent;
        float h = horizontal ? totalExtent : 1;
        w = Math.Max(w, 1); h = Math.Max(h, 1);

        var uniforms = pattern.GetUniforms(ctx);
        float exponent = 2.0f;
        if (uniforms.TryGetValue("exponent", out var exp)) exponent = exp;

        int stopCount = 8;
        var stops = new CanvasGradientStop[stopCount];
        for (int i = 0; i < stopCount; i++)
        {
            float t = (float)i / (stopCount - 1);
            float glow = (float)Math.Pow(1.0 - t, exponent);
            byte alpha = (byte)(255 * glow * ctx.Intensity * ctx.Opacity);
            stops[i] = new CanvasGradientStop(t, Color.FromArgb(alpha, ctx.R, ctx.G, ctx.B));
        }

        using var brush = new CanvasLinearGradientBrush(ds, stops);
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

        ds.FillRectangle(0, 0, w, h, brush);
    }

    private static void RenderHlsl(
        CanvasDrawingSession ds,
        PixelShaderEffect effect,
        IPattern pattern,
        PatternContext ctx,
        float totalExtent,
        bool horizontal,
        float edgeLength)
    {
        using var uvSource = CreateUVEncodedSource(ds, horizontal, edgeLength, totalExtent);

        effect.Properties["color"] = new Vector4(ctx.R / 255f, ctx.G / 255f, ctx.B / 255f, 1f);
        foreach (var kv in pattern.GetUniforms(ctx))
            effect.Properties[kv.Key] = kv.Value;
        effect.Properties["opacity"] = ctx.Opacity;
        effect.Source1 = uvSource;
        ds.DrawImage(effect);
    }

    private static PixelShaderEffect? TryGetCompiledShader(IPattern pattern)
    {
        string? resourceName = pattern.CompiledShaderResource;
        if (string.IsNullOrWhiteSpace(resourceName)) return null;

        string key = resourceName;
        if (_shaderCache.TryGetValue(key, out var cached))
            return cached;

        try
        {
            var asm = typeof(PatternRenderer).Assembly;
            using var stream = asm.GetManifestResourceStream(resourceName);
            if (stream == null) return null;

            var bytes = new byte[stream.Length];
            stream.Read(bytes, 0, bytes.Length);

            var effect = new PixelShaderEffect(bytes);
            _shaderCache[key] = effect;
            return effect;
        }
        catch
        {
            return null;
        }
    }

    public static (float Width, float Height) GetPatternSize(EdgeRect edge, EdgePosition pos, float totalExtent)
    {
        bool horizontal = pos is EdgePosition.Top or EdgePosition.Bottom;
        float edgeLength = horizontal ? edge.Width : edge.Height;
        return horizontal ? (edgeLength, totalExtent) : (totalExtent, edgeLength);
    }

    private static CanvasCommandList CreateUVEncodedSource(
        CanvasDrawingSession parentDs, bool horizontal, float edgeLength, float totalExtent)
    {
        float w = horizontal ? edgeLength : totalExtent;
        float h = horizontal ? totalExtent : edgeLength;

        var cmdList = new CanvasCommandList(parentDs);
        using (var clds = cmdList.CreateDrawingSession())
        {
            clds.Clear(Color.FromArgb(0, 0, 0, 0));

            // R = U channel (along the edge)
            using var uBrush = new CanvasLinearGradientBrush(clds,
                new[] {
                    new CanvasGradientStop(0, Color.FromArgb(255, 0, 0, 0)),
                    new CanvasGradientStop(1, Color.FromArgb(255, 255, 0, 0))
                });
            if (horizontal)
            {
                uBrush.StartPoint = new Vector2(0, 0);
                uBrush.EndPoint = new Vector2(w, 0);
            }
            else
            {
                uBrush.StartPoint = new Vector2(0, 0);
                uBrush.EndPoint = new Vector2(0, h);
            }
            clds.FillRectangle(0, 0, w, h, uBrush);

            // G = V channel (distance from edge), additive blend
            clds.Blend = CanvasBlend.Add;
            using var vBrush = new CanvasLinearGradientBrush(clds,
                new[] {
                    new CanvasGradientStop(0, Color.FromArgb(255, 0, 0, 0)),
                    new CanvasGradientStop(1, Color.FromArgb(255, 0, 255, 0))
                });
            if (horizontal)
            {
                vBrush.StartPoint = new Vector2(0, 0);
                vBrush.EndPoint = new Vector2(0, h);
            }
            else
            {
                vBrush.StartPoint = new Vector2(0, 0);
                vBrush.EndPoint = new Vector2(w, 0);
            }
            clds.FillRectangle(0, 0, w, h, vBrush);
        }
        return cmdList;
    }
}

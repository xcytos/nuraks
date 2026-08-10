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
/// </summary>
public static class PatternRenderer
{
    private static readonly Dictionary<string, PixelShaderEffect> _shaderCache = new();

    /// <summary>
    /// Render the pattern into a command list. The result has dimensions
    /// (edgeLength x totalExtent) for horizontal edges or
    /// (totalExtent x edgeLength) for vertical edges.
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

        using var uvSource = CreateUVEncodedSource(parentDs, horizontal, edgeLength, totalExtent);

        var effect = GetOrCompileShader(parentDs, pattern.ShaderSource);

        effect.Properties["color"] = new Vector4(ctx.R / 255f, ctx.G / 255f, ctx.B / 255f, 1f);
        foreach (var kv in pattern.GetUniforms(ctx))
            effect.Properties[kv.Key] = kv.Value;
        effect.Properties["opacity"] = ctx.Opacity;
        effect.Source1 = uvSource;

        var cmdList = new CanvasCommandList(parentDs);
        using (var clds = cmdList.CreateDrawingSession())
        {
            clds.Clear(Color.FromArgb(0, 0, 0, 0));
            clds.DrawImage(effect, 0, 0);
        }

        return cmdList;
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

    private static PixelShaderEffect GetOrCompileShader(CanvasDrawingSession ds, string hlsl)
    {
        string key = hlsl.GetHashCode().ToString();
        if (_shaderCache.TryGetValue(key, out var cached))
            return cached;

        var effect = new PixelShaderEffect(hlsl.GetBytes());

        _shaderCache[key] = effect;
        return effect;
    }

    private static byte[] GetBytes(this string s)
    {
        return System.Text.Encoding.UTF8.GetBytes(s);
    }
}

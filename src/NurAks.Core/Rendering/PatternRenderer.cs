using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;
using NurAks.Common.Enums;
using NurAks.Common.Interfaces;
using System.Collections.Concurrent;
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
    private static readonly ConcurrentDictionary<string, PixelShaderEffect> _shaderCache = new();

    // Keyed by edge position + size so every edge gets its own target. Win2D
    // command lists hold a reference to images drawn into them (playback happens
    // when the parent session flushes). Sharing one target between edges with
    // equal dimensions (Top/Bottom, Left/Right) would make each edge play back
    // the last edge's content.
    private static readonly ConcurrentDictionary<(EdgePosition, int, int), CanvasRenderTarget> _targetCache = new();

    // Cached per-edge mask targets containing the perpendicular boundary fade
    // gradient, composited over the pattern via CanvasComposite.SourceIn.
    // Keyed identically to _targetCache so every edge gets its own mask size.
    // Static caches are bounded: stale entries (size/edge changes) are disposed
    // and cleared once the cache grows past a cap so leaked targets can't grow
    // unbounded across window/DPI changes.
    private static readonly ConcurrentDictionary<(EdgePosition, int, int), CanvasRenderTarget> _maskCache = new();
    private const int MaxCachedTargets = 32;

    // Perpendicular falloff stops. The pattern fades from the physical screen
    // edge (v=0) inward, and must reach alpha 0 at the inner zone boundary so it
    // never renders as a hard-edged box. Alpha is held strong near the edge so
    // the pattern stays visible, then fades to 0 well before the inner edge.
    private static readonly CanvasGradientStop[] BoundaryFadeStops =
    {
        new(0.00f, Color.FromArgb(235, 255, 255, 255)),
        new(0.30f, Color.FromArgb(180, 255, 255, 255)),
        new(0.55f, Color.FromArgb(90, 255, 255, 255)),
        new(0.80f, Color.FromArgb(25, 255, 255, 255)),
        new(1.00f, Color.FromArgb(0, 255, 255, 255))
    };

    /// <summary>
    /// Build (and cache) a mask render target sized (w,h) containing a
    /// perpendicular linear gradient that is opaque near the physical screen
    /// edge (v=0) and transparent at the inner zone boundary (v=1). Composited
    /// with CanvasComposite.SourceIn over the pattern, the mask multiplies the
    /// pattern's alpha so it fades out before reaching a hard edge — keeping
    /// every pattern looking like a soft edge-glow regardless of the shader's
    /// own alpha at v=1.
    /// </summary>
    private static CanvasRenderTarget GetBoundaryMask(CanvasDrawingSession clds, EdgePosition pos, int w, int h)
    {
        var key = (pos, w, h);
        if (_maskCache.TryGetValue(key, out var cached) && cached != null)
            return cached;

        TrimCache(_maskCache);
        cached = new CanvasRenderTarget(clds, w, h);
        using (var rds = cached.CreateDrawingSession())
        {
            rds.Clear(Color.FromArgb(0, 0, 0, 0));
            using var brush = new CanvasLinearGradientBrush(rds, BoundaryFadeStops, CanvasEdgeBehavior.Clamp, CanvasAlphaMode.Premultiplied);

            brush.StartPoint = pos switch
            {
                EdgePosition.Top => new Vector2(0, 0),
                EdgePosition.Bottom => new Vector2(0, h),
                EdgePosition.Left => new Vector2(0, 0),
                EdgePosition.Right => new Vector2(w, 0),
                _ => new Vector2(0, 0)
            };

            brush.EndPoint = pos switch
            {
                EdgePosition.Top => new Vector2(0, h),
                EdgePosition.Bottom => new Vector2(0, 0),
                EdgePosition.Left => new Vector2(w, 0),
                EdgePosition.Right => new Vector2(0, 0),
                _ => new Vector2(0, 0)
            };

            rds.FillRectangle(0, 0, w, h, brush);
        }

        _maskCache[key] = cached;
        return cached;
    }

    private static CanvasRenderTarget GetTarget(CanvasDrawingSession clds, EdgePosition pos, int w, int h)
    {
        var key = (pos, w, h);
        if (_targetCache.TryGetValue(key, out var cached) && cached != null)
            return cached;

        TrimCache(_targetCache);
        TrimShaderCache();
        cached = new CanvasRenderTarget(clds, w, h);
        _targetCache[key] = cached;
        return cached;
    }

    /// <summary>
    /// Keep the static target caches bounded: when they grow past the cap,
    /// dispose every cached target and reset. Targets are device-bound Win2D
    /// resources, so unbounded growth across window/DPI/thickness changes would
    /// leak GPU memory.
    /// </summary>
    private static void TrimCache(ConcurrentDictionary<(EdgePosition, int, int), CanvasRenderTarget> cache)
    {
        if (cache.Count < MaxCachedTargets)
            return;

        foreach (var kv in cache)
            kv.Value?.Dispose();
        cache.Clear();
    }

    private static void TrimShaderCache()
    {
        if (_shaderCache.Count < MaxCachedTargets)
            return;

        foreach (var kv in _shaderCache)
            kv.Value?.Dispose();
        _shaderCache.Clear();
    }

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

            var shader = TryGetCompiledShader(pattern);
            if (shader != null)
            {
                var (uvScale, uvOffset, uvSwap) = EdgeGeometry.GetUVTransform(pos, edgeLength, totalExtent);

                shader.Properties["color"] = new Vector4(ctx.R / 255f, ctx.G / 255f, ctx.B / 255f, 1f);
                foreach (var kv in pattern.GetUniforms(ctx))
                    shader.Properties[kv.Key] = kv.Value;
                shader.Properties["opacity"] = ctx.Opacity;
                shader.Properties["uvScale"] = uvScale;
                shader.Properties["uvOffset"] = uvOffset;
                shader.Properties["uvSwap"] = uvSwap;

                // Render the generative shader into a render target sized exactly
                // (w,h). A source-less PixelShaderEffect has no intrinsic output
                // size; when drawn with a bare DrawImage it fills whatever target
                // it lands on. By bouncing it through a fixed-size render target
                // we guarantee the command list stays bounded to the edge zone and
                // SV_POSITION spans (0,0)-(w,h) on every edge.
                var rt = GetTarget(clds, pos, (int)Math.Ceiling(w), (int)Math.Ceiling(h));
                using (var rds = rt.CreateDrawingSession())
                {
                    rds.Clear(Color.FromArgb(0, 0, 0, 0));
                    rds.DrawImage(shader);
                }

                var mask = GetBoundaryMask(clds, pos, (int)Math.Ceiling(w), (int)Math.Ceiling(h));
                using var composite = new CompositeEffect
                {
                    Mode = CanvasComposite.SourceIn
                };
                composite.Sources.Add(mask);
                composite.Sources.Add(rt);

                clds.FillRectangle(0, 0, w, h, Windows.UI.Color.FromArgb(0, 255, 255, 255));
                clds.DrawImage(composite, 0f, 0f);
            }
            else
            {
                RenderGradient(clds, pattern, ctx, w, h);
            }
        }

        return cmdList;
    }

    private static void RenderGradient(
        CanvasDrawingSession ds,
        IPattern pattern,
        PatternContext ctx,
        float w,
        float h)
    {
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
        if (w > h)
        {
            // Horizontal edge: gradient goes down (perpendicular)
            brush.StartPoint = new Vector2(0, 0);
            brush.EndPoint = new Vector2(0, h);
        }
        else
        {
            // Vertical edge: gradient goes right (perpendicular)
            brush.StartPoint = new Vector2(0, 0);
            brush.EndPoint = new Vector2(w, 0);
        }

        ds.FillRectangle(0, 0, w, h, brush);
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
            int totalRead = 0;
            while (totalRead < bytes.Length)
            {
                int read = stream.Read(bytes, totalRead, bytes.Length - totalRead);
                if (read == 0) break;
                totalRead += read;
            }

            var effect = new PixelShaderEffect(bytes);
            _shaderCache[key] = effect;
            return effect;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Shader load failed: {resourceName} — {ex.Message}");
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

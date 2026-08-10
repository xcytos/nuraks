using Microsoft.Graphics.Canvas;
using Windows.UI;
using NurAks.Common.Enums;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

/// <summary>
/// Renders edge lighting with styles, gradients and animations.
/// </summary>
public class EdgeLightingRenderer : IDisposable
{
    private readonly EdgeRenderer _edgeRenderer;
    private readonly AnimationEngine _animationEngine;
    private readonly PatternRegistry _patternRegistry;
    private float _totalTime;
    private bool _disposed;

    /// <summary>Optional procedural pattern; when set, replaces the traditional style switch.</summary>
    public IPattern? ActivePattern { get; set; }

    public PatternRegistry PatternRegistry => _patternRegistry;

    public EdgeLightingRenderer()
    {
        _edgeRenderer = new EdgeRenderer();
        _animationEngine = new AnimationEngine();
        _patternRegistry = PatternRegistry.CreateDefaults();
    }

    /// <summary>Render all enabled edges.</summary>
    public void Render(CanvasDrawingSession ds, EdgeLightingState state, float screenWidth, float screenHeight, float elapsedMs)
    {
        _totalTime += elapsedMs * 0.001f;

        foreach (var edge in state.Edges.Where(e => e.Value.IsEnabled))
        {
            var edgeConfig = edge.Value;
            if (!Enum.TryParse<EdgePosition>(edge.Key, out var edgePosition))
                continue;

            var edgeRect = EdgeGeometry.GetEdgeRect(
                edgePosition,
                screenWidth,
                screenHeight,
                edgeConfig.Thickness);

            var frame = _animationEngine.Update(edgeConfig.EdgeId, edgeConfig.GetAnimationConfig(), elapsedMs);
            var color = GetEdgeColor(edgeConfig, frame);
            var gradient = state.Gradients.FirstOrDefault(g => g.Id == edgeConfig.GradientId);
            var opacity = Math.Clamp(edgeConfig.GetOpacityFloat() * frame.OpacityFactor, 0f, 1f);

            if (state.HcrEnabled && state.HardwareTheme != null)
            {
                var (r, g, b) = state.HardwareTheme.GetAccentRgb();
                color = Color.FromArgb(255, r, g, b);
                gradient = null;
            }

            RenderEdge(ds, edgeRect, edgePosition, edgeConfig, color, gradient, opacity);
        }
    }

    private Color GetEdgeColor(EdgeConfigState config, AnimationFrame frame)
    {
        if (frame.ColorOverride.HasValue)
        {
            var (r, g, b) = frame.ColorOverride.Value;
            return Color.FromArgb(255, r, g, b);
        }

        return Color.FromArgb(255, config.Red, config.Green, config.Blue);
    }

    private void RenderEdge(
        CanvasDrawingSession ds,
        EdgeRect rect,
        EdgePosition position,
        EdgeConfigState config,
        Color color,
        GradientConfig? gradient,
        float opacity)
    {
        var style = config.Style;
        var thickness = config.Thickness;
        var falloff = config.Falloff;
        var softness = config.Softness;
        var blurRadius = config.BlurRadius;
        var blendMode = config.BlendMode;

        if (ActivePattern != null)
        {
            var ctx = new PatternContext
            {
                R = color.R, G = color.G, B = color.B,
                Opacity = opacity,
                Intensity = 1f,
                Thickness = thickness,
                FalloffDist = EdgeRenderer.Remap(falloff, 0, 100, 0, thickness * 4f),
                TotalExtent = thickness + EdgeRenderer.Remap(falloff, 0, 100, 0, thickness * 4f),
                Time = _totalTime
            };

            string? rsrc = ActivePattern.CompiledShaderResource;
            if (!string.IsNullOrEmpty(rsrc))
            {
                // Draw HLSL effect directly onto main canvas at edge position
                var asm = typeof(PatternRenderer).Assembly;
                using var stream = asm.GetManifestResourceStream(rsrc);
                if (stream != null)
                {
                    var bytes = new byte[stream.Length];
                    stream.Read(bytes, 0, bytes.Length);
                    var effect = new Microsoft.Graphics.Canvas.Effects.PixelShaderEffect(bytes);

                    float totalExtent = ctx.TotalExtent;
                    bool horizontal = position is Common.Enums.EdgePosition.Top or Common.Enums.EdgePosition.Bottom;
                    float el = horizontal ? rect.Width : rect.Height;
                    float pw = horizontal ? el : totalExtent;
                    float ph = horizontal ? totalExtent : el;

                    effect.Properties["color"] = new System.Numerics.Vector4(ctx.R / 255f, ctx.G / 255f, ctx.B / 255f, 1f);
                    foreach (var kv in ActivePattern.GetUniforms(ctx))
                        effect.Properties[kv.Key] = kv.Value;
                    effect.Properties["opacity"] = ctx.Opacity;
                    effect.Properties["uvScale"] = new System.Numerics.Vector2(1f / pw, 1f / ph);

                    EdgeRenderer.DrawStyled(ds, rect, position, blurRadius, softness, falloff, blendMode, (d, r, p) =>
                    {
                        using var layer = d.CreateLayer(1f, new Windows.Foundation.Rect(r.X, r.Y, pw, ph));
                        d.DrawImage(effect, new System.Numerics.Vector2(r.X, r.Y));
                    });
                }
            }
            else
            {
                // Gradient fallback via PatternRenderer
                using var patternOutput = PatternRenderer.Render(ds, ActivePattern, rect, position, ctx);
                EdgeRenderer.DrawStyled(ds, rect, position, blurRadius, softness, falloff, blendMode, (d, r, p) =>
                {
                    d.DrawImage(patternOutput, r.X, r.Y);
                });
            }
            return;
        }

        if (gradient != null && gradient.Stops.Count > 0)
        {
            _edgeRenderer.DrawGradientEdge(ds, rect, position, gradient, style, thickness, opacity, falloff, softness, blurRadius, blendMode);
            return;
        }

        switch (style)
        {
            case EdgeStyle.Solid:
                _edgeRenderer.DrawSolid(ds, rect, position, color, opacity, thickness, falloff, softness, blurRadius, blendMode);
                break;

            case EdgeStyle.Border:
                _edgeRenderer.DrawBorder(ds, rect, position, color, opacity, thickness, falloff, softness, blurRadius, blendMode);
                break;

            case EdgeStyle.Glow:
                _edgeRenderer.DrawGlow(ds, rect, position, color, opacity, thickness, blurRadius, falloff, softness, blendMode);
                break;

            case EdgeStyle.Ambient:
                _edgeRenderer.DrawAmbient(ds, rect, position, color, opacity, thickness, falloff, softness, blurRadius, blendMode);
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
            _edgeRenderer.Dispose();
            _disposed = true;
        }
    }

    ~EdgeLightingRenderer()
    {
        Dispose(false);
    }
}

/// <summary>State for edge lighting rendering.</summary>
public class EdgeLightingState
{
    public Dictionary<string, EdgeConfigState> Edges { get; set; } = new()
    {
        ["Top"] = new EdgeConfigState { EdgeId = "Top" },
        ["Bottom"] = new EdgeConfigState { EdgeId = "Bottom" },
        ["Left"] = new EdgeConfigState { EdgeId = "Left" },
        ["Right"] = new EdgeConfigState { EdgeId = "Right" }
    };

    /// <summary>Gradient library (resolved by id).</summary>
    public List<GradientConfig> Gradients { get; set; } = new();

    /// <summary>Whether the hardware theme accent overrides manual colors.</summary>
    public bool HcrEnabled { get; set; }

    /// <summary>Latest hardware theme snapshot, or null when disconnected/cleared.</summary>
    public HardwareThemeData? HardwareTheme { get; set; }
}

/// <summary>Configuration state for a single edge.</summary>
public class EdgeConfigState
{
    public string EdgeId { get; set; } = "";
    public bool IsEnabled { get; set; }
    public EdgeStyle Style { get; set; } = EdgeStyle.Solid;
    public byte Red { get; set; } = 255;
    public byte Green { get; set; } = 255;
    public byte Blue { get; set; } = 255;
    public string GradientId { get; set; } = string.Empty;
    public int Thickness { get; set; } = 5;
    public int Opacity { get; set; } = 100;
    public int Falloff { get; set; } = 0;
    public int Softness { get; set; } = 0;
    public int BlurRadius { get; set; } = 0;
    public BlendMode BlendMode { get; set; } = BlendMode.Normal;
    public AnimationType Animation { get; set; } = AnimationType.Static;
    public float AnimationSpeed { get; set; } = 1.0f;
    public int AnimationIntensity { get; set; } = 50;

    public float GetOpacityFloat() => Opacity / 100f;

    public AnimationConfig GetAnimationConfig() => new()
    {
        Type = Animation,
        Speed = AnimationSpeed,
        Intensity = AnimationIntensity
    };
}

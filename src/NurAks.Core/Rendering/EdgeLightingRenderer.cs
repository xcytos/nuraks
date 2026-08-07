using Microsoft.Graphics.Canvas;
using Windows.UI;
using NurAks.Common.Enums;
using Color = Windows.UI.Color;

namespace NurAks.Core.Rendering;

/// <summary>
/// Renders edge lighting with styles and animations.
/// </summary>
public class EdgeLightingRenderer : IDisposable
{
    private readonly EdgeRenderer _edgeRenderer;
    private readonly AnimationEngine _animationEngine;
    private bool _disposed;

    public EdgeLightingRenderer()
    {
        _edgeRenderer = new EdgeRenderer();
        _animationEngine = new AnimationEngine();
    }

    /// <summary>Render all enabled edges.</summary>
    public void Render(CanvasDrawingSession ds, EdgeLightingState state, float screenWidth, float screenHeight, float elapsedMs)
    {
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

            var color = GetEdgeColor(edgeConfig, edge.Key, elapsedMs);
            var opacity = edgeConfig.GetOpacityFloat();

            RenderEdge(ds, edgeRect, edgeConfig, color, opacity);
        }
    }

    private Color GetEdgeColor(EdgeConfigState config, string edgeId, float elapsedMs)
    {
        var animConfig = config.GetAnimationConfig();
        var frame = _animationEngine.Update(edgeId, animConfig, elapsedMs);

        if (frame.ColorOverride.HasValue)
        {
            var (r, g, b) = frame.ColorOverride.Value;
            return Color.FromArgb(255, r, g, b);
        }

        return Color.FromArgb(255, config.Red, config.Green, config.Blue);
    }

    private void RenderEdge(CanvasDrawingSession ds, EdgeRect rect, EdgeConfigState config, Color color, float baseOpacity)
    {
        var style = config.Style;
        var thickness = config.Thickness;

        switch (style)
        {
            case EdgeStyle.Solid:
                _edgeRenderer.DrawSolid(ds, rect, color, thickness);
                break;

            case EdgeStyle.Border:
                _edgeRenderer.DrawBorder(ds, rect, color, thickness);
                break;

            case EdgeStyle.Glow:
                _edgeRenderer.DrawGlow(ds, rect, color, thickness, 10f);
                break;

            case EdgeStyle.Ambient:
                _edgeRenderer.DrawAmbient(ds, rect, color, thickness, baseOpacity);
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
    public int Thickness { get; set; } = 5;
    public int Opacity { get; set; } = 100;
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

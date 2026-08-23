using Windows.UI;
using NurAks.Common.Enums;

namespace NurAks.Core.Rendering;

/// <summary>
/// Processes animations for edge lighting.
/// </summary>
public class AnimationEngine
{
    private readonly Dictionary<string, AnimationState> _states = new();

    /// <summary>Update animation state for an edge.</summary>
    public AnimationFrame Update(string edgeId, AnimationConfig config, float elapsedMs)
    {
        if (!_states.TryGetValue(edgeId, out var state))
        {
            state = new AnimationState();
            _states[edgeId] = state;
        }

        if (config.Type == AnimationType.Static || !state.IsPlaying)
        {
            return new AnimationFrame
            {
                OpacityFactor = 1.0f,
                ColorOverride = null
            };
        }

        float delta = elapsedMs * config.Speed * 0.001f;

        switch (config.Type)
        {
            case AnimationType.Breathing:
                return UpdateBreathing(state, config, delta);

            case AnimationType.Rainbow:
                return UpdateRainbow(state, config, delta);

            default:
                return new AnimationFrame { OpacityFactor = 1.0f };
        }
    }

    private AnimationFrame UpdateBreathing(AnimationState state, AnimationConfig config, float delta)
    {
        state.Phase += delta * MathF.PI;
        if (state.Phase > MathF.PI * 2)
            state.Phase -= MathF.PI * 2;

        float breathFactor = (MathF.Sin(state.Phase) + 1f) / 2f;
        float intensity = config.Intensity / 100f;
        float opacity = 1f - (intensity * (1f - breathFactor));

        return new AnimationFrame
        {
            OpacityFactor = opacity,
            ColorOverride = null
        };
    }

    private AnimationFrame UpdateRainbow(AnimationState state, AnimationConfig config, float delta)
    {
        state.Phase += delta * 0.5f;
        if (state.Phase > 1f)
            state.Phase -= 1f;

        float hue = state.Phase * 360f;
        var color = HslToRgb(hue, 1f, 0.5f);

        return new AnimationFrame
        {
            OpacityFactor = 1.0f,
            ColorOverride = color
        };
    }

    /// <summary>Start animation for an edge.</summary>
    public void Start(string edgeId)
    {
        if (_states.TryGetValue(edgeId, out var state))
            state.IsPlaying = true;
    }

    /// <summary>Stop animation for an edge.</summary>
    public void Stop(string edgeId)
    {
        if (_states.TryGetValue(edgeId, out var state))
            state.IsPlaying = false;
    }

    /// <summary>Reset animation state.</summary>
    public void Reset(string edgeId)
    {
        _states.Remove(edgeId);
    }

    /// <summary>Remove animation state for edges no longer present in the active set.</summary>
    public void PurgeInactiveEdges(ISet<string> activeEdgeIds)
    {
        var keys = new List<string>(_states.Keys);
        foreach (var key in keys)
        {
            if (!activeEdgeIds.Contains(key))
                _states.Remove(key);
        }
    }

    private static (byte R, byte G, byte B) HslToRgb(float h, float s, float l)
    {
        float c = (1f - MathF.Abs(2f * l - 1f)) * s;
        float x = c * (1f - MathF.Abs((h / 60f) % 2f - 1f));
        float m = l - c / 2f;

        float r, g, b;
        if (h < 60) { r = c; g = x; b = 0; }
        else if (h < 120) { r = x; g = c; b = 0; }
        else if (h < 180) { r = 0; g = c; b = x; }
        else if (h < 240) { r = 0; g = x; b = c; }
        else if (h < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }

        return (
            (byte)((r + m) * 255),
            (byte)((g + m) * 255),
            (byte)((b + m) * 255)
        );
    }
}

/// <summary>Animation state for an edge.</summary>
public class AnimationState
{
    public float Phase { get; set; }
    public bool IsPlaying { get; set; } = true;
}

/// <summary>Result of animation update.</summary>
public struct AnimationFrame
{
    public float OpacityFactor { get; set; }
    public (byte R, byte G, byte B)? ColorOverride { get; set; }
}

/// <summary>Animation configuration.</summary>
public class AnimationConfig
{
    public AnimationType Type { get; set; } = AnimationType.Static;
    public float Speed { get; set; } = 1.0f;
    public int Intensity { get; set; } = 50;
    public bool IsForward { get; set; } = true;
    public int DelayMs { get; set; } = 0;
    public int LoopCount { get; set; } = 0;
}

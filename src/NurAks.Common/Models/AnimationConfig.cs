using NurAks.Common.Enums;

namespace NurAks.Common.Models;

/// <summary>
/// Configuration for edge lighting animations.
/// </summary>
public class AnimationConfig
{
    /// <summary>Type of animation.</summary>
    public AnimationType Type { get; set; } = AnimationType.Static;

    /// <summary>Animation speed multiplier (0.1-10.0).</summary>
    public float Speed { get; set; } = 1.0f;

    /// <summary>Animation intensity for breathing effect (0-100).</summary>
    public int Intensity { get; set; } = 50;

    /// <summary>Animation direction (true = forward, false = reverse).</summary>
    public bool IsForward { get; set; } = true;

    /// <summary>Start delay in milliseconds (0-5000).</summary>
    public int DelayMs { get; set; } = 0;

    /// <summary>Loop count (0 = infinite).</summary>
    public int LoopCount { get; set; } = 0;

    /// <summary>Current animation state (for runtime).</summary>
    public float CurrentPhase { get; set; } = 0f;

    /// <summary>Whether animation is currently playing.</summary>
    public bool IsPlaying { get; set; } = false;

    /// <summary>Update animation for current frame.</summary>
    /// <param name="elapsedMs">Time since last frame in milliseconds.</param>
    /// <returns>Current animation factor (0.0-1.0).</returns>
    public float Update(float elapsedMs)
    {
        if (Type == AnimationType.Static || !IsPlaying)
            return 1.0f;

        float delta = elapsedMs * Speed * 0.001f;

        switch (Type)
        {
            case AnimationType.Breathing:
                CurrentPhase += delta * MathF.PI;
                if (CurrentPhase > MathF.PI * 2)
                    CurrentPhase -= MathF.PI * 2;
                float breathFactor = (MathF.Sin(CurrentPhase) + 1f) / 2f;
                float intensity = Intensity / 100f;
                return 1f - (intensity * (1f - breathFactor));

            case AnimationType.Rainbow:
                CurrentPhase += delta * 0.5f;
                if (CurrentPhase > 1f)
                    CurrentPhase -= 1f;
                return 1f; // Rainbow affects color, not opacity

            default:
                return 1f;
        }
    }

    /// <summary>Get current rainbow color (HSL to RGB).</summary>
    public (byte R, byte G, byte B) GetRainbowColor()
    {
        float hue = CurrentPhase * 360f;
        return HslToRgb(hue, 1f, 0.5f);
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

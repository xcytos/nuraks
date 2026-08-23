namespace NurAks.Common.Effects;

/// <summary>Keyboard color effects computable as a pure function of time.</summary>
public enum ColorEffectType
{
    /// <summary>Holds the chosen base color steady.</summary>
    Static,
    /// <summary>Rotates through the full hue wheel.</summary>
    ColorCycle,
    /// <summary>Hard on/off flashing of the base color.</summary>
    Strobing,
    /// <summary>Smooth sinusoidal fade in and out of the base color.</summary>
    Breathing,
    /// <summary>Full-spectrum hue rotation with a traveling brightness wave.</summary>
    RainbowWave,
    /// <summary>Rapid random hue jumps on every beat.</summary>
    Disco,
    /// <summary>Alternating red/blue emergency flash.</summary>
    Police,
    /// <summary>Sharp pulse that decays like a comet passing each cycle.</summary>
    Comet,
    /// <summary>Warm flickering fire tones around the base color's red channel.</summary>
    FireFlicker,
    /// <summary>Slow cool green/teal/purple aurora drift.</summary>
    Aurora
}

public readonly record struct ColorFrame(byte R, byte G, byte B);

/// <summary>
/// Deterministic, allocation-free color effect math. Every effect is a pure function of
/// elapsed time so it can be unit-tested without hardware, a socket, or a UI thread.
/// </summary>
public static class ColorEffectEngine
{
    /// <summary>Effect frames are produced at 20 fps (50 ms), fast enough for smooth motion
    /// while keeping the WebSocket JSON-RPC traffic modest.</summary>
    public const int FrameIntervalMs = 50;

    public static IReadOnlyList<ColorEffectType> BasicEffects { get; } = new[]
    {
        ColorEffectType.Static, ColorEffectType.ColorCycle, ColorEffectType.Strobing,
        ColorEffectType.Breathing, ColorEffectType.RainbowWave
    };

    public static IReadOnlyList<ColorEffectType> AdvancedEffects { get; } = new[]
    {
        ColorEffectType.Disco, ColorEffectType.Police, ColorEffectType.Comet,
        ColorEffectType.FireFlicker, ColorEffectType.Aurora
    };

    public static string DisplayName(ColorEffectType type) => type switch
    {
        ColorEffectType.Static => "Static",
        ColorEffectType.ColorCycle => "Color Cycle",
        ColorEffectType.Strobing => "Strobing",
        ColorEffectType.Breathing => "Breathing",
        ColorEffectType.RainbowWave => "Rainbow Wave",
        ColorEffectType.Disco => "Disco",
        ColorEffectType.Police => "Police",
        ColorEffectType.Comet => "Comet",
        ColorEffectType.FireFlicker => "Fire Flicker",
        ColorEffectType.Aurora => "Aurora",
        _ => type.ToString()
    };

    /// <summary>Computes the frame for an effect at time <paramref name="tSeconds"/>.</summary>
    /// <param name="speed">Multiplier where 1.0 is the natural pace of the effect.</param>
    public static ColorFrame ComputeFrame(ColorEffectType type, double tSeconds, byte r, byte g, byte b, double speed = 1.0)
    {
        var t = Math.Max(0, tSeconds) * Math.Max(0.05, speed);
        return type switch
        {
            ColorEffectType.Static => new ColorFrame(r, g, b),
            ColorEffectType.ColorCycle => HueCycle(t, r, g, b),
            ColorEffectType.Strobing => Strobe(t, r, g, b),
            ColorEffectType.Breathing => Breathe(t, r, g, b),
            ColorEffectType.RainbowWave => RainbowWave(t),
            ColorEffectType.Disco => Disco(t, r, g, b),
            ColorEffectType.Police => Police(t),
            ColorEffectType.Comet => Comet(t, r, g, b),
            ColorEffectType.FireFlicker => FireFlicker(t, r),
            ColorEffectType.Aurora => Aurora(t),
            _ => new ColorFrame(r, g, b)
        };
    }

    private static ColorFrame HueCycle(double t, byte r, byte g, byte b)
    {
        var baseHue = RgbHue(r, g, b);
        var hue = (baseHue + t * 60.0) % 360.0;
        return HsvToRgb(hue, 1.0, 1.0);
    }

    private static ColorFrame Strobe(double t, byte r, byte g, byte b)
    {
        var on = Math.Floor(t * 4.0) % 2.0 == 0.0;
        return on ? new ColorFrame(r, g, b) : new ColorFrame(0, 0, 0);
    }

    private static ColorFrame Breathe(double t, byte r, byte g, byte b)
    {
        const double period = 2.0;
        var factor = (1.0 - Math.Cos(2.0 * Math.PI * t / period)) / 2.0;
        return Scale(r, g, b, factor);
    }

    private static ColorFrame RainbowWave(double t)
    {
        var hue = (t * 90.0) % 360.0;
        var value = 0.75 + 0.25 * Math.Sin(2.0 * Math.PI * t / 1.5);
        return HsvToRgb(hue, 1.0, value);
    }

    private static ColorFrame Disco(double t, byte r, byte g, byte b)
    {
        const double beat = 0.25;
        var beatIndex = (long)Math.Floor(t / beat);
        var goldenAngleHue = (beatIndex * 137.508) % 360.0;
        var baseSat = r == 0 && g == 0 && b == 0 ? 1.0 : 0.85;
        return HsvToRgb(goldenAngleHue, baseSat, 1.0);
    }

    private static ColorFrame Police(double t)
    {
        var redPhase = Math.Floor(t * 2.0) % 2.0 == 0.0;
        return redPhase ? new ColorFrame(255, 0, 0) : new ColorFrame(0, 0, 255);
    }

    private static ColorFrame Comet(double t, byte r, byte g, byte b)
    {
        const double period = 1.0;
        var phase = t % period;
        var intensity = Math.Pow(1.0 - phase / period, 3.0);
        return Scale(r, g, b, intensity);
    }

    private static ColorFrame FireFlicker(double t, byte baseR)
    {
        var flicker = 0.5
                      + 0.30 * Math.Sin(2.0 * Math.PI * t / 0.37)
                      + 0.20 * Math.Sin(2.0 * Math.PI * t / 0.11 + 1.7);
        flicker = Math.Clamp(flicker, 0.15, 1.0);
        byte r = (byte)Math.Clamp(baseR == 0 ? 255 : baseR * flicker, 0, 255);
        byte g = (byte)Math.Clamp(r * 0.45 * flicker, 0, 255);
        byte b = (byte)Math.Clamp(g * 0.18, 0, 255);
        return new ColorFrame(r, g, b);
    }

    private static ColorFrame Aurora(double t)
    {
        var hue = 150.0 + 60.0 * Math.Sin(2.0 * Math.PI * t / 7.0);
        var value = 0.55 + 0.35 * Math.Sin(2.0 * Math.PI * t / 4.3 + 0.9);
        return HsvToRgb(NormalizeHue(hue), 0.65, value);
    }

    private static ColorFrame Scale(byte r, byte g, byte b, double factor) =>
        new(
            (byte)Math.Clamp(r * factor, 0, 255),
            (byte)Math.Clamp(g * factor, 0, 255),
            (byte)Math.Clamp(b * factor, 0, 255));

    public static double RgbHue(byte r, byte g, byte b)
    {
        double rn = r / 255.0, gn = g / 255.0, bn = b / 255.0;
        double max = Math.Max(rn, Math.Max(gn, bn));
        double min = Math.Min(rn, Math.Min(gn, bn));
        if (Math.Abs(max - min) < 1e-9) return 0.0;
        double delta = max - min;
        double hue = max switch
        {
            _ when max == rn => 60.0 * (((gn - bn) / delta) % 6.0),
            _ when max == gn => 60.0 * (((bn - rn) / delta) + 2.0),
            _ => 60.0 * (((rn - gn) / delta) + 4.0)
        };
        return NormalizeHue(hue);
    }

    internal static double NormalizeHue(double hue)
    {
        hue %= 360.0;
        return hue < 0 ? hue + 360.0 : hue;
    }

    public static ColorFrame HsvToRgb(double h, double s, double v)
    {
        h = NormalizeHue(h);
        s = Math.Clamp(s, 0.0, 1.0);
        v = Math.Clamp(v, 0.0, 1.0);
        double c = v * s;
        double x = c * (1.0 - Math.Abs(h / 60.0 % 2.0 - 1.0));
        double m = v - c;
        (double r, double g, double b) = (h < 60.0, h < 120.0, h < 180.0, h < 240.0, h < 300.0) switch
        {
            (true, _, _, _, _) => (c, x, 0.0),
            (_, true, _, _, _) => (x, c, 0.0),
            (_, _, true, _, _) => (0.0, c, x),
            (_, _, _, true, _) => (0.0, x, c),
            _ => h < 360.0 ? (x, 0.0, c) : (c, 0.0, 0.0)
        };
        return new ColorFrame(
            (byte)Math.Clamp((r + m) * 255.0, 0, 255),
            (byte)Math.Clamp((g + m) * 255.0, 0, 255),
            (byte)Math.Clamp((b + m) * 255.0, 0, 255));
    }
}

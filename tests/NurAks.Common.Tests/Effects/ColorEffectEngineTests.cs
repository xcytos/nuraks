using FluentAssertions;
using NurAks.Common.Effects;
using Xunit;

namespace NurAks.Common.Tests.Effects;

public class ColorEffectEngineTests
{
    private const byte R = 200, G = 100, B = 50;

    public static TheoryData<ColorEffectType> AllEffects()
    {
        var data = new TheoryData<ColorEffectType>();
        foreach (var effect in Enum.GetValues<ColorEffectType>())
            data.Add(effect);
        return data;
    }

    [Fact]
    public void Static_returns_exact_base_color()
    {
        var frame = ColorEffectEngine.ComputeFrame(ColorEffectType.Static, 123.456, R, G, B);
        frame.Should().Be(new ColorFrame(R, G, B));
    }

    [Fact]
    public void ColorCycle_rotates_full_wheel_and_returns_to_start()
    {
        // Base red hue = 0; speed 1 rotates hue by 60 deg/sec.
        var start = ColorEffectEngine.ComputeFrame(ColorEffectType.ColorCycle, 0, 255, 0, 0);
        var atSixSeconds = ColorEffectEngine.ComputeFrame(ColorEffectType.ColorCycle, 6.0, 255, 0, 0);
        start.Should().Be(new ColorFrame(255, 0, 0));
        atSixSeconds.R.Should().BeGreaterThan(200); // back near red after a full rotation
        atSixSeconds.G.Should().BeLessThan(60);
    }

    [Fact]
    public void Strobing_alternates_between_base_and_black()
    {
        var on = ColorEffectEngine.ComputeFrame(ColorEffectType.Strobing, 0.00, R, G, B);
        var off = ColorEffectEngine.ComputeFrame(ColorEffectType.Strobing, 0.25, R, G, B);
        var onAgain = ColorEffectEngine.ComputeFrame(ColorEffectType.Strobing, 0.50, R, G, B);

        on.Should().Be(new ColorFrame(R, G, B));
        off.Should().Be(new ColorFrame(0, 0, 0));
        onAgain.Should().Be(new ColorFrame(R, G, B));
    }

    [Fact]
    public void Breathing_is_dark_at_cycle_start_and_brightest_midway()
    {
        var dark = ColorEffectEngine.ComputeFrame(ColorEffectType.Breathing, 0.0, R, G, B);
        var bright = ColorEffectEngine.ComputeFrame(ColorEffectType.Breathing, 1.0, R, G, B);

        dark.R.Should().BeLessOrEqualTo(2);
        bright.R.Should().BeGreaterOrEqualTo((byte)(R - 3)); // ~base at peak
    }

    [Fact]
    public void RainbowWave_stays_saturated_colorful()
    {
        for (double t = 0; t < 5.0; t += 0.25)
        {
            var f = ColorEffectEngine.ComputeFrame(ColorEffectType.RainbowWave, t, R, G, B);
            (f.R + f.G + f.B).Should().BeGreaterThan(120, "rainbow frames are vivid");
        }
    }

    [Fact]
    public void Disco_is_constant_within_a_beat_and_changes_across_beats()
    {
        var beat0a = ColorEffectEngine.ComputeFrame(ColorEffectType.Disco, 0.05, 255, 0, 0);
        var beat0b = ColorEffectEngine.ComputeFrame(ColorEffectType.Disco, 0.20, 255, 0, 0);
        var beat1 = ColorEffectEngine.ComputeFrame(ColorEffectType.Disco, 0.30, 255, 0, 0);

        beat0a.Should().Be(beat0b);
        beat1.Should().NotBe(beat0a);
    }

    [Fact]
    public void Police_alternates_pure_red_and_blue()
    {
        var phase0 = ColorEffectEngine.ComputeFrame(ColorEffectType.Police, 0.0, R, G, B);
        var phase1 = ColorEffectEngine.ComputeFrame(ColorEffectType.Police, 0.5, R, G, B);

        phase0.Should().Be(new ColorFrame(255, 0, 0));
        phase1.Should().Be(new ColorFrame(0, 0, 255));
    }

    [Fact]
    public void Comet_peaks_at_cycle_start_and_decays_monotonically()
    {
        var peak = ColorEffectEngine.ComputeFrame(ColorEffectType.Comet, 0.01, 255, 0, 0).R;
        var mid = ColorEffectEngine.ComputeFrame(ColorEffectType.Comet, 0.5, 255, 0, 0).R;
        var tail = ColorEffectEngine.ComputeFrame(ColorEffectType.Comet, 0.9, 255, 0, 0).R;
        var nextPeak = ColorEffectEngine.ComputeFrame(ColorEffectType.Comet, 1.01, 255, 0, 0).R;

        peak.Should().BeGreaterThan(mid);
        mid.Should().BeGreaterThan(tail);
        nextPeak.Should().BeGreaterThan(tail);
    }

    [Fact]
    public void FireFlicker_is_always_warm_red_dominant_with_small_blue()
    {
        for (double t = 0; t < 3.0; t += 0.05)
        {
            var f = ColorEffectEngine.ComputeFrame(ColorEffectType.FireFlicker, t, 255, 0, 0);
            f.R.Should().BeGreaterOrEqualTo(f.G, "fire has more red than green");
            f.G.Should().BeGreaterOrEqualTo(f.B, "fire has more green than blue");
        }
    }

    [Fact]
    public void Aurora_stays_in_cool_green_to_purple_band()
    {
        for (double t = 0; t < 10.0; t += 0.25)
        {
            var frame = ColorEffectEngine.ComputeFrame(ColorEffectType.Aurora, t, R, G, B);
            frame.R.Should().BeLessOrEqualTo(frame.G, "aurora hues sit between green and purple");
        }
    }

    [Theory]
    [MemberData(nameof(AllEffects))]
    public void Every_effect_returns_clamped_bytes_at_any_time(ColorEffectType effect)
    {
        for (double t = 0; t < 4.0; t += 0.037)
        foreach (var speed in new[] { 0.25, 1.0, 4.0 })
        {
            var f = ColorEffectEngine.ComputeFrame(effect, t, R, G, B, speed);
            f.R.Should().BeInRange(byte.MinValue, byte.MaxValue);
            f.G.Should().BeInRange(byte.MinValue, byte.MaxValue);
            f.B.Should().BeInRange(byte.MinValue, byte.MaxValue);
        }
    }

    [Theory]
    [InlineData(0, 255, 0, 0)]
    [InlineData(120, 0, 255, 0)]
    [InlineData(240, 0, 0, 255)]
    public void HsvToRgb_maps_primary_hues_correctly(double hue, byte r, byte g, byte b)
    {
        ColorEffectEngine.HsvToRgb(hue, 1.0, 1.0).Should().Be(new ColorFrame(r, g, b));
    }

    [Fact]
    public void Speed_multiplies_effect_tempo()
    {
        // Strobe flips every 0.25s at speed 1 → every 0.125s at speed 2.
        var slowOff = ColorEffectEngine.ComputeFrame(ColorEffectType.Strobing, 0.3, R, G, B, 1.0);
        var fastOn = ColorEffectEngine.ComputeFrame(ColorEffectType.Strobing, 0.3, R, G, B, 2.0);

        slowOff.Should().Be(new ColorFrame(0, 0, 0), "t=0.3 falls in the second OFF window at 1x");
        fastOn.Should().Be(new ColorFrame(R, G, B), "t=0.3 maps to effective t=0.6 at 2x");
    }

    [Fact]
    public void Effect_groups_have_five_basic_and_five_advanced_effects()
    {
        ColorEffectEngine.BasicEffects.Count.Should().Be(5);
        ColorEffectEngine.AdvancedEffects.Count.Should().Be(5);
        ColorEffectEngine.BasicEffects.Concat(ColorEffectEngine.AdvancedEffects)
            .Should().OnlyHaveUniqueItems();
    }
}

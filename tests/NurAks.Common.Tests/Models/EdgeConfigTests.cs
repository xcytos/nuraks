using FluentAssertions;
using NurAks.Common.Enums;
using NurAks.Common.Models;
using Xunit;

namespace NurAks.Common.Tests.Models;

public class EdgeConfigTests
{
    [Fact]
    public void DefaultValues_AreCorrect()
    {
        var config = new EdgeConfig();

        config.IsEnabled.Should().BeFalse();
        config.Style.Should().Be(EdgeStyle.Solid);
        config.Red.Should().Be(255);
        config.Green.Should().Be(255);
        config.Blue.Should().Be(255);
        config.Thickness.Should().Be(5);
        config.Opacity.Should().Be(100);
        config.Corner.Should().Be(CornerStyle.Sharp);
        config.Animation.Should().Be(AnimationType.Static);
        config.AnimationSpeed.Should().Be(1.0f);
        config.AnimationIntensity.Should().Be(50);
    }

    [Fact]
    public void GetColor_ReturnsRGB()
    {
        var config = new EdgeConfig { Red = 100, Green = 150, Blue = 200 };

        var (r, g, b) = config.GetColor();

        r.Should().Be(100);
        g.Should().Be(150);
        b.Should().Be(200);
    }

    [Fact]
    public void SetColor_UpdatesProperties()
    {
        var config = new EdgeConfig();

        config.SetColor(50, 100, 150);

        config.Red.Should().Be(50);
        config.Green.Should().Be(100);
        config.Blue.Should().Be(150);
    }

    [Fact]
    public void SetColorFromHex_ValidHexWithHash()
    {
        var config = new EdgeConfig();

        config.SetColorFromHex("#FF5500");

        config.Red.Should().Be(255);
        config.Green.Should().Be(85);
        config.Blue.Should().Be(0);
    }

    [Fact]
    public void SetColorFromHex_ValidHexWithoutHash()
    {
        var config = new EdgeConfig();

        config.SetColorFromHex("FF5500");

        config.Red.Should().Be(255);
        config.Green.Should().Be(85);
        config.Blue.Should().Be(0);
    }

    [Fact]
    public void SetColorFromHex_InvalidLength_DoesNotChange()
    {
        var config = new EdgeConfig { Red = 100, Green = 100, Blue = 100 };

        config.SetColorFromHex("FFF");

        config.Red.Should().Be(100);
        config.Green.Should().Be(100);
        config.Blue.Should().Be(100);
    }

    [Fact]
    public void GetColorAsHex_ReturnsFormatted()
    {
        var config = new EdgeConfig { Red = 255, Green = 85, Blue = 0 };

        var hex = config.GetColorAsHex();

        hex.Should().Be("#FF5500");
    }

    [Fact]
    public void GetOpacityFloat_ReturnsNormalized()
        {
        var config100 = new EdgeConfig { Opacity = 100 };
        var config50 = new EdgeConfig { Opacity = 50 };
        var config0 = new EdgeConfig { Opacity = 0 };

        config100.GetOpacityFloat().Should().Be(1.0f);
        config50.GetOpacityFloat().Should().Be(0.5f);
        config0.GetOpacityFloat().Should().Be(0.0f);
    }
}

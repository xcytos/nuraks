using FluentAssertions;
using NurAks.Common.Enums;
using NurAks.Common.Models;
using NurAks.Presets;
using Xunit;

namespace NurAks.Presets.Tests;

public class PresetManagerTests : IDisposable
{
    private readonly PresetManager _manager = new();
    private readonly string _testDir;

    public PresetManagerTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"NurAksTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_testDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDir))
            Directory.Delete(_testDir, true);
    }

    [Fact]
    public void Initialize_LoadsFourBuiltInPresets()
    {
        _manager.Initialize();

        _manager.Presets.Should().HaveCountGreaterOrEqualTo(4);
        _manager.GetBuiltInPresets().Should().HaveCount(4);
    }

    [Fact]
    public void GetBuiltInPresets_ReturnsFour()
    {
        _manager.Initialize();

        var builtins = _manager.GetBuiltInPresets().ToList();

        builtins.Should().HaveCount(4);
        builtins.Should().Contain(p => p.Id == "builtin-minimal");
        builtins.Should().Contain(p => p.Id == "builtin-cyberpunk");
        builtins.Should().Contain(p => p.Id == "builtin-ocean");
        builtins.Should().Contain(p => p.Id == "builtin-aurora");
    }

    [Fact]
    public void GetPreset_ExistingPreset_ReturnsConfig()
    {
        _manager.Initialize();

        var preset = _manager.GetPreset("builtin-minimal");

        preset.Should().NotBeNull();
        preset!.Name.Should().Be("Minimal");
    }

    [Fact]
    public void GetPreset_NonExistingPreset_ReturnsNull()
    {
        _manager.Initialize();

        var preset = _manager.GetPreset("non-existing");

        preset.Should().BeNull();
    }

    [Fact]
    public void GetAllPresets_ReturnsAll()
    {
        _manager.Initialize();

        var all = _manager.GetAllPresets().ToList();

        all.Should().HaveCountGreaterOrEqualTo(4);
        all.Should().Contain(p => p.IsBuiltIn);
    }

    [Fact]
    public void SavePreset_AddsCustomPreset()
    {
        _manager.Initialize();

        var preset = new PresetConfig
        {
            Id = "custom-test",
            Name = "Test Preset",
            EdgeLighting = new EdgeLightingConfig
            {
                IsEnabled = true,
                Top = new EdgeConfig { IsEnabled = true, Red = 100, Green = 200, Blue = 50, Thickness = 10 }
            }
        };

        _manager.SavePreset(preset);

        _manager.Presets.Should().ContainKey("custom-test");
        _manager.GetCustomPresets().Should().Contain(p => p.Id == "custom-test");
    }

    [Fact]
    public void DeletePreset_CustomPreset_ReturnsTrue()
    {
        _manager.Initialize();
        var preset = new PresetConfig
        {
            Id = "custom-delete",
            Name = "Delete Me",
            EdgeLighting = new EdgeLightingConfig { IsEnabled = false }
        };
        _manager.SavePreset(preset);

        var result = _manager.DeletePreset("custom-delete");

        result.Should().BeTrue();
        _manager.GetPreset("custom-delete").Should().BeNull();
    }

    [Fact]
    public void DeletePreset_BuiltInPreset_ReturnsFalse()
    {
        _manager.Initialize();

        var result = _manager.DeletePreset("builtin-minimal");

        result.Should().BeFalse();
        _manager.GetPreset("builtin-minimal").Should().NotBeNull();
    }

    [Fact]
    public void MinimalPreset_HasCorrectConfig()
    {
        _manager.Initialize();

        var preset = _manager.GetPreset("builtin-minimal")!;

        preset.EdgeLighting.IsEnabled.Should().BeTrue();
        preset.EdgeLighting.Top.IsEnabled.Should().BeTrue();
        preset.EdgeLighting.Top.Style.Should().Be(EdgeStyle.Border);
        preset.EdgeLighting.Top.Thickness.Should().Be(2);
    }
}

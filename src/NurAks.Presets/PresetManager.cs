using System.Text.Json;
using NurAks.Common.Enums;
using NurAks.Common.Models;

namespace NurAks.Presets;

/// <summary>
/// Manages preset loading, saving, and built-in presets.
/// </summary>
public class PresetManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _presetsDir;
    private readonly Dictionary<string, PresetConfig> _presets = new();

    public IReadOnlyDictionary<string, PresetConfig> Presets => _presets;

    public PresetManager()
    {
        _presetsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NurAks", "Presets");
    }

    /// <summary>Initialize with built-in presets.</summary>
    public void Initialize()
    {
        Directory.CreateDirectory(_presetsDir);
        LoadBuiltInPresets();
        LoadCustomPresets();
    }

    private void LoadBuiltInPresets()
    {
        var minimal = new PresetConfig
        {
            Id = "builtin-minimal",
            Name = "Minimal",
            Description = "Subtle white border, no animation",
            IsBuiltIn = true,
            EdgeLighting = new EdgeLightingConfig
            {
                IsEnabled = true,
                Top = new EdgeConfig { IsEnabled = true, Style = EdgeStyle.Border, Red = 255, Green = 255, Blue = 255, Thickness = 2, Opacity = 50 },
                Bottom = new EdgeConfig { IsEnabled = false },
                Left = new EdgeConfig { IsEnabled = false },
                Right = new EdgeConfig { IsEnabled = false }
            }
        };

        var cyberpunk = new PresetConfig
        {
            Id = "builtin-cyberpunk",
            Name = "Cyberpunk",
            Description = "Neon pink/blue, breathing effect",
            IsBuiltIn = true,
            EdgeLighting = new EdgeLightingConfig
            {
                IsEnabled = true,
                Top = new EdgeConfig { IsEnabled = true, Style = EdgeStyle.Glow, Red = 255, Green = 0, Blue = 255, Thickness = 10, Animation = AnimationType.Breathing, AnimationSpeed = 1.5f },
                Bottom = new EdgeConfig { IsEnabled = true, Style = EdgeStyle.Glow, Red = 0, Green = 255, Blue = 255, Thickness = 10, Animation = AnimationType.Breathing, AnimationSpeed = 1.5f },
                Left = new EdgeConfig { IsEnabled = false },
                Right = new EdgeConfig { IsEnabled = false }
            }
        };

        var ocean = new PresetConfig
        {
            Id = "builtin-ocean",
            Name = "Ocean",
            Description = "Blue gradient, gentle wave",
            IsBuiltIn = true,
            EdgeLighting = new EdgeLightingConfig
            {
                IsEnabled = true,
                Top = new EdgeConfig { IsEnabled = true, Style = EdgeStyle.Ambient, Red = 0, Green = 100, Blue = 200, Thickness = 20, Animation = AnimationType.Breathing, AnimationSpeed = 0.5f },
                Bottom = new EdgeConfig { IsEnabled = true, Style = EdgeStyle.Ambient, Red = 0, Green = 150, Blue = 255, Thickness = 20, Animation = AnimationType.Breathing, AnimationSpeed = 0.5f },
                Left = new EdgeConfig { IsEnabled = false },
                Right = new EdgeConfig { IsEnabled = false }
            }
        };

        var aurora = new PresetConfig
        {
            Id = "builtin-aurora",
            Name = "Aurora",
            Description = "Green/purple, rainbow cycle",
            IsBuiltIn = true,
            EdgeLighting = new EdgeLightingConfig
            {
                IsEnabled = true,
                Top = new EdgeConfig { IsEnabled = true, Style = EdgeStyle.Glow, Red = 0, Green = 255, Blue = 100, Thickness = 8, Animation = AnimationType.Rainbow, AnimationSpeed = 0.3f },
                Bottom = new EdgeConfig { IsEnabled = true, Style = EdgeStyle.Glow, Red = 150, Green = 0, Blue = 255, Thickness = 8, Animation = AnimationType.Rainbow, AnimationSpeed = 0.3f },
                Left = new EdgeConfig { IsEnabled = false },
                Right = new EdgeConfig { IsEnabled = false }
            }
        };

        _presets[minimal.Id] = minimal;
        _presets[cyberpunk.Id] = cyberpunk;
        _presets[ocean.Id] = ocean;
        _presets[aurora.Id] = aurora;
    }

    private void LoadCustomPresets()
    {
        if (!Directory.Exists(_presetsDir)) return;

        foreach (var file in Directory.GetFiles(_presetsDir, "*.json"))
        {
            try
            {
                string json = File.ReadAllText(file);
                var preset = JsonSerializer.Deserialize<PresetConfig>(json, JsonOptions);
                if (preset != null && !preset.IsBuiltIn)
                {
                    _presets[preset.Id] = preset;
                }
            }
            catch { }
        }
    }

    /// <summary>Save a custom preset.</summary>
    public void SavePreset(PresetConfig preset)
    {
        preset.IsBuiltIn = false;
        preset.ModifiedAt = DateTime.UtcNow;
        _presets[preset.Id] = preset;

        string json = JsonSerializer.Serialize(preset, JsonOptions);
        string path = Path.Combine(_presetsDir, $"{preset.Id}.json");
        File.WriteAllText(path, json);
    }

    /// <summary>Delete a custom preset.</summary>
    public bool DeletePreset(string presetId)
    {
        if (_presets.TryGetValue(presetId, out var preset) && !preset.IsBuiltIn)
        {
            _presets.Remove(presetId);
            string path = Path.Combine(_presetsDir, $"{presetId}.json");
            if (File.Exists(path)) File.Delete(path);
            return true;
        }
        return false;
    }

    /// <summary>Get a preset by ID.</summary>
    public PresetConfig? GetPreset(string presetId)
    {
        _presets.TryGetValue(presetId, out var preset);
        return preset;
    }

    /// <summary>Get all presets.</summary>
    public IEnumerable<PresetConfig> GetAllPresets() => _presets.Values;

    /// <summary>Get built-in presets.</summary>
    public IEnumerable<PresetConfig> GetBuiltInPresets() => _presets.Values.Where(p => p.IsBuiltIn);

    /// <summary>Get custom presets.</summary>
    public IEnumerable<PresetConfig> GetCustomPresets() => _presets.Values.Where(p => !p.IsBuiltIn);
}

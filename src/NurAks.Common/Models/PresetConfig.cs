namespace NurAks.Common.Models;

/// <summary>
/// Preset configuration for saving/loading edge lighting states.
/// </summary>
public class PresetConfig
{
    /// <summary>Unique identifier for this preset.</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>Display name.</summary>
    public string Name { get; set; } = "New Preset";

    /// <summary>Preset description.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Whether this is a built-in preset (cannot be deleted).</summary>
    public bool IsBuiltIn { get; set; } = false;

    /// <summary>Creation timestamp.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Last modified timestamp.</summary>
    public DateTime ModifiedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Edge lighting configuration.</summary>
    public EdgeLightingConfig EdgeLighting { get; set; } = new();

    /// <summary>Create preset from current configuration.</summary>
    public static PresetConfig FromConfig(string name, AppConfig config)
    {
        return new PresetConfig
        {
            Name = name,
            EdgeLighting = config.EdgeLighting,
            CreatedAt = DateTime.UtcNow,
            ModifiedAt = DateTime.UtcNow
        };
    }

    /// <summary>Apply this preset to the application config.</summary>
    public void ApplyTo(AppConfig config)
    {
        config.EdgeLighting = EdgeLighting;
    }
}

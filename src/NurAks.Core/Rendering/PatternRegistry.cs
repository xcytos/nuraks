using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

/// <summary>
/// Central registry of all procedural patterns.
/// The renderer queries the registry for a pattern by ID; patterns are
/// registered once at startup and are immutable.
/// Note: Registration must complete before rendering starts.
/// Concurrent reads are safe; concurrent writes are not.
/// </summary>
public sealed class PatternRegistry
{
    private readonly Dictionary<string, IPattern> _patterns = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, IPattern> Patterns => _patterns;

    /// <summary>Register a pattern. Replaces any existing registration with the same ID.</summary>
    public void Register(string id, IPattern pattern)
    {
        _patterns[id] = pattern;
    }

    /// <summary>Look up a pattern by ID, or null.</summary>
    public IPattern? Get(string id)
    {
        _patterns.TryGetValue(id, out var pattern);
        return pattern;
    }

    /// <summary>Pre-populate with the built-in pattern library.</summary>
    public static PatternRegistry CreateDefaults()
    {
        var registry = new PatternRegistry();
        registry.Register("edge-emission", new EdgeEmissionPattern());
        registry.Register("particle-wave", new ParticleWavePattern());
        registry.Register("ocean-water", new OceanWaterPattern());
        registry.Register("fluid-wave", new FluidWavePattern());
        registry.Register("sine-wave", new SineWavePattern());
        registry.Register("radial-pulse", new RadialPulsePattern());
        return registry;
    }
}

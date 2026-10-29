using NurAks.Common.Interfaces;
using System.Collections.Concurrent;

namespace NurAks.Wallpaper;

/// <summary>
/// Central registry of all full-screen wallpaper patterns.
/// Extends the existing PatternRegistry.cs:12 pattern.
///
/// Evidence: PatternRegistry.cs:32 — CreateDefaults() pre-populates built-in patterns
/// Evidence: PatternRegistry.cs:19 — Register(id, pattern) replaces existing registration
/// Evidence: PatternRegistry.cs:26 — Get(id) returns IPattern? or null
/// </summary>
public sealed class WallpaperPatternRegistry
{
    private readonly ConcurrentDictionary<string, IWallpaperPattern> _patterns = new();

    public IReadOnlyDictionary<string, IWallpaperPattern> Patterns => _patterns;

    public void Register(string id, IWallpaperPattern pattern)
    {
        _patterns[id] = pattern;
    }

    public IWallpaperPattern? Get(string id)
    {
        _patterns.TryGetValue(id, out var pattern);
        return pattern;
    }

    /// <summary>Pre-populate with all built-in wallpaper patterns.</summary>
    public static WallpaperPatternRegistry CreateDefaults()
    {
        var registry = new WallpaperPatternRegistry();

        // Phase 2 patterns — geometric artworks
        registry.Register("mandelbrot", new MandelbrotPattern());
        registry.Register("sdf-tiles", new SdfTilesPattern());
        registry.Register("julia", new JuliaPattern());
        registry.Register("voronoi", new VoronoiPattern());
        registry.Register("truchet", new TruchetPattern());
        registry.Register("flowfield", new FlowFieldPattern());

        // Hexagonal rings pattern — full-screen shader with RGB sync
        registry.Register("hex-rings", new HexRingPattern());

        // Adapt existing edge patterns for full-screen use
        registry.Register("ocean-water-wall", new WallpaperCompatiblePattern(
            new Core.Rendering.OceanWaterPattern()));
        registry.Register("fluid-wave-wall", new WallpaperCompatiblePattern(
            new Core.Rendering.FluidWavePattern()));

        return registry;
    }
}

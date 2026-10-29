using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Collections.Concurrent;

namespace NurAks.Wallpaper;

/// <summary>
/// Manages wallpaper configuration state, pattern registry access,
/// and live pattern switching. Thread-safe via sync root.
///
/// Evidence: EdgeLightingController.cs:10 manages EdgeLightingState
/// with lock-based UpdateConfig pattern.
/// </summary>
public class WallpaperController : IDisposable
{
    private readonly object _syncRoot = new();
    private WallpaperConfig _config;
    private IWallpaperPattern? _activePattern;
    private WallpaperPatternRegistry _registry;
    private bool _disposed;

    public WallpaperConfig Config => _config;
    public IWallpaperPattern? ActivePattern => _activePattern;

    public WallpaperController()
    {
        _config = new WallpaperConfig();
        _registry = WallpaperPatternRegistry.CreateDefaults();
    }

    public void ApplyConfig(WallpaperConfig config)
    {
        lock (_syncRoot)
        {
            _config = config;
            _activePattern = string.IsNullOrEmpty(config.PatternId)
                ? null
                : _registry.Get(config.PatternId);
        }
    }

    public void SetActivePattern(string? patternId)
    {
        lock (_syncRoot)
        {
            if (string.IsNullOrEmpty(patternId))
            {
                _activePattern = null;
                _config.PatternId = string.Empty;
            }
            else
            {
                _activePattern = _registry.Get(patternId);
                _config.PatternId = patternId;
            }
        }
    }

    public void SetPatternParam(string key, float value)
    {
        lock (_syncRoot)
        {
            _config.PatternParams[key] = value;
        }
    }

    public IReadOnlyList<WallpaperPatternInfo> GetAvailablePatterns()
    {
        return _registry.Patterns
            .Select(kv => new WallpaperPatternInfo
            {
                Id = kv.Key,
                Name = kv.Value.Name,
                Description = kv.Value.Description,
                Category = kv.Value.Category,
                SupportsRgbSync = kv.Value.SupportsRgbSync
            })
            .ToList();
    }

    /// <summary>Get all registered patterns (for shader pre-loading).</summary>
    public IEnumerable<IWallpaperPattern> GetAllPatterns() =>
        _registry.Patterns.Values;

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            _disposed = true;
        }
    }

    ~WallpaperController() => Dispose(false);
}

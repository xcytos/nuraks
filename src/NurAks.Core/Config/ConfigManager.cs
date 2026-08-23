using System.Text.Json;
using NurAks.Common.Models;

namespace NurAks.Core.Config;

/// <summary>
/// Manages application configuration loading and saving.
/// </summary>
public class ConfigManager : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    private readonly string _configDir;
    private readonly string _configFile;
    private AppConfig _config;
    private FileSystemWatcher? _watcher;
    private bool _disposed;
    private bool _loading;

    public AppConfig Config => _config;

    public ConfigManager()
    {
        _configDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NurAks");
        _configFile = Path.Combine(_configDir, "config.json");
        _config = new AppConfig();
    }

    /// <summary>Load configuration from file.</summary>
    public AppConfig Load()
    {
        try
        {
            if (File.Exists(_configFile))
            {
                string json = File.ReadAllText(_configFile);
                _config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions) ?? new AppConfig();
            }
            else
            {
                _config = new AppConfig();
                Save();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Config load failed: {ex.Message}");
            _config = new AppConfig();
        }

        return _config;
    }

    /// <summary>Save configuration to file.</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(_configDir);
            string json = JsonSerializer.Serialize(_config, JsonOptions);
            File.WriteAllText(_configFile, json);
        }
        catch
        {
            // Silently fail on save errors
        }
    }

    /// <summary>Reset configuration to defaults.</summary>
    public void ResetToDefaults()
    {
        _config = new AppConfig();
        Save();
    }

    /// <summary>Get configuration directory path.</summary>
    public string GetConfigDirectory() => _configDir;

    /// <summary>Get configuration file path.</summary>
    public string GetConfigFilePath() => _configFile;

    /// <summary>Start watching for config file changes.</summary>
    public void StartWatching(Action onChanged)
    {
        _watcher = new FileSystemWatcher(_configDir, "config.json")
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size
        };

        _watcher.Changed += (s, e) =>
        {
            if (e.ChangeType == WatcherChangeTypes.Changed)
            {
                if (_loading) return;
                _loading = true;
                try
                {
                    Load();
                    onChanged?.Invoke();
                }
                finally
                {
                    _loading = false;
                }
            }
        };

        _watcher.EnableRaisingEvents = true;
    }

    /// <summary>Stop watching for config file changes.</summary>
    public void StopWatching()
    {
        if (_watcher != null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Dispose();
            _watcher = null;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            StopWatching();
            _disposed = true;
        }
    }

    ~ConfigManager()
    {
        Dispose(false);
    }
}

using Microsoft.Win32;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Core.Config;

namespace NurAks.Core;

/// <summary>
/// Main application manager coordinating all services.
/// </summary>
public class AppManager : IDisposable
{
    private readonly ConfigManager _configManager;
    private readonly IEdgeLightingService _edgeLightingService;
    private bool _disposed;

    public ConfigManager ConfigManager => _configManager;
    public IEdgeLightingService EdgeLightingService => _edgeLightingService;

    public AppManager(IEdgeLightingService edgeLightingService)
    {
        _configManager = new ConfigManager();
        _edgeLightingService = edgeLightingService;
    }

    /// <summary>Initialize the application.</summary>
    public async Task InitializeAsync()
    {
        _configManager.Load();
        await _edgeLightingService.InitializeAsync();
        _edgeLightingService.ApplyConfig(_configManager.Config.EdgeLighting);

        if (_configManager.Config.EdgeLighting.IsEnabled)
        {
            _edgeLightingService.Start();
        }
    }

    /// <summary>Start edge lighting.</summary>
    public void StartEdgeLighting()
    {
        _configManager.Config.EdgeLighting.IsEnabled = true;
        _configManager.Save();
        _edgeLightingService.Start();
    }

    /// <summary>Stop edge lighting.</summary>
    public void StopEdgeLighting()
    {
        _configManager.Config.EdgeLighting.IsEnabled = false;
        _configManager.Save();
        _edgeLightingService.Stop();
    }

    /// <summary>Toggle edge lighting.</summary>
    public void ToggleEdgeLighting()
    {
        if (_configManager.Config.EdgeLighting.IsEnabled)
            StopEdgeLighting();
        else
            StartEdgeLighting();
    }

    /// <summary>Apply configuration changes.</summary>
    public void ApplyConfig()
    {
        _configManager.Save();
        _edgeLightingService.ApplyConfig(_configManager.Config.EdgeLighting);
    }

    /// <summary>Set auto-start with Windows.</summary>
    public void SetAutoStart(bool enabled)
    {
        const string appName = "NurAks";
        string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName
            ?? throw new InvalidOperationException("Unable to determine executable path");

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);

            if (key != null)
            {
                if (enabled)
                    key.SetValue(appName, exePath);
                else
                    key.DeleteValue(appName, false);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"SetAutoStart failed: {ex.Message}");
        }
    }

    /// <summary>Check if auto-start is enabled.</summary>
    public bool IsAutoStartEnabled()
    {
        const string appName = "NurAks";

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", false);

            return key?.GetValue(appName) != null;
        }
        catch
        {
            return false;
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
            _edgeLightingService.Dispose();
            _configManager.Dispose();
            _disposed = true;
        }
    }

    ~AppManager()
    {
        Dispose(false);
    }
}

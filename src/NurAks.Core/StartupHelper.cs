namespace NurAks.Core;

/// <summary>
/// Helper for application startup tasks.
/// </summary>
public static class StartupHelper
{
    private static readonly string AppDataPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "NurAks");

    private static readonly string FirstRunFile = Path.Combine(AppDataPath, "first_run.flag");

    /// <summary>Check if this is the first run.</summary>
    public static bool IsFirstRun()
    {
        return !File.Exists(FirstRunFile);
    }

    /// <summary>Mark first run as complete.</summary>
    public static void MarkFirstRunComplete()
    {
        Directory.CreateDirectory(AppDataPath);
        File.WriteAllText(FirstRunFile, DateTime.UtcNow.ToString("O"));
    }

    /// <summary>Get application version.</summary>
    public static string GetVersion()
    {
        return "1.0.0";
    }

    /// <summary>Get application data directory.</summary>
    public static string GetAppDataDirectory()
    {
        return AppDataPath;
    }

    /// <summary>Ensure all required directories exist.</summary>
    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(AppDataPath);
        Directory.CreateDirectory(Path.Combine(AppDataPath, "Presets"));
        Directory.CreateDirectory(Path.Combine(AppDataPath, "Logs"));
    }
}

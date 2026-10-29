using System.Diagnostics;
using System.IO;

namespace NurAks.Common;

/// <summary>
/// Simple file-based debug logger for tracing startup crashes.
/// Writes to %APPDATA%/NurAks/debug.log.
/// </summary>
public static class DebugLog
{
    private static readonly string LogPath =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "NurAks", "debug.log");

    private static readonly object Lock = new();

    public static void Log(string message)
    {
        lock (Lock)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                File.AppendAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] {message}\n");
            }
            catch
            {
                Debug.WriteLine(message);
            }
        }
    }

    public static void LogError(string message)
    {
        Log($"[ERROR] {message}");
    }

    public static void LogError(Exception ex, string context = "")
    {
        var msg = $"[ERROR] {context} {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}";
        Log(msg);
    }

    /// <summary>Clear the log file (for fresh debugging session).</summary>
    public static void Clear()
    {
        try
        {
            File.WriteAllText(LogPath, $"[{DateTime.Now:HH:mm:ss.fff}] === Debug log cleared ===\n");
        }
        catch { }
    }
}

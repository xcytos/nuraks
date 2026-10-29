using NurAks.Common.Models;

namespace NurAks.Common.Interfaces;

/// <summary>
/// Full-screen wallpaper engine service. Manages the render loop, multi-monitor
/// overlay windows, and live config updates.
/// </summary>
public interface IWallpaperEngine : IDisposable
{
    bool IsRunning { get; }
    int ScreenWidth { get; }
    int ScreenHeight { get; }
    double CurrentFps { get; }

    Task InitializeAsync(int screenWidth, int screenHeight, IEnumerable<IntPtr> displayHandles);
    void Start();
    void Stop();
    void Toggle();
    void ApplyConfig(WallpaperConfig config);
    void SetActivePattern(string? patternId);
    IReadOnlyList<WallpaperPatternInfo> GetAvailablePatterns();

    /// <summary>
    /// Render the active pattern once into an offscreen target at the requested
    /// size and return BGRA8 pixels (for the in-app live preview). Returns null
    /// if no pattern is active or rendering is unavailable.
    /// </summary>
    byte[]? RenderPreviewFrame(int width, int height);
}

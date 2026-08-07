using System.Diagnostics;

namespace NurAks.Core;

/// <summary>
/// Monitors application performance metrics.
/// </summary>
public class PerformanceMonitor : IDisposable
{
    private readonly Stopwatch _uptime = new();
    private readonly Process _process;
    private bool _disposed;

    public double CurrentFps { get; private set; }
    public double RamUsageMb { get; private set; }
    public double CpuUsagePercent { get; private set; }
    public TimeSpan Uptime => _uptime.Elapsed;

    public PerformanceMonitor()
    {
        _process = Process.GetCurrentProcess();
    }

    /// <summary>Start monitoring.</summary>
    public void Start()
    {
        _uptime.Start();
    }

    /// <summary>Update metrics (call once per second).</summary>
    public void Update()
    {
        _process.Refresh();
        RamUsageMb = _process.WorkingSet64 / 1024.0 / 1024.0;

        var cpuTime = _process.TotalProcessorTime;
        var elapsed = _uptime.Elapsed;
        CpuUsagePercent = elapsed.TotalSeconds > 0
            ? (cpuTime.TotalSeconds / elapsed.TotalSeconds) * 100.0
            : 0;
    }

    /// <summary>Update FPS counter.</summary>
    public void UpdateFps(double fps)
    {
        CurrentFps = fps;
    }

    /// <summary>Get performance summary.</summary>
    public string GetSummary()
    {
        return $"FPS: {CurrentFps:F0} | RAM: {RamUsageMb:F1}MB | CPU: {CpuUsagePercent:F1}%";
    }

    /// <summary>Check if performance is within targets.</summary>
    public bool IsWithinTargets()
    {
        return CurrentFps >= 55 &&
               RamUsageMb < 50 &&
               CpuUsagePercent < 10;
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
            _uptime.Stop();
            _process.Dispose();
            _disposed = true;
        }
    }

    ~PerformanceMonitor()
    {
        Dispose(false);
    }
}

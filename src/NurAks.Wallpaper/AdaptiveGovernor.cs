using NurAks.Common;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NurAks.Wallpaper;

/// <summary>
/// Phase C — Adaptive Glass: process-scoped performance governor (spec 718bd008).
///
/// Sampler: GetProcessTimes (kernel+user delta / wall delta / core count) on a 4s
/// cadence on its OWN thread — process-scoped numbers, never contends with the
/// render thread. Inputs: CPU% (4s EWMA), power source (GetSystemPowerStatus),
/// available memory (low-memory guard), Phase A heal state (occlusion/degraded).
/// Output: QualityTier + per-frame render_scale + target_fps + shader quality
/// (u_quality) + RGB/telemetry cadence, applied only at frame boundaries.
///
/// Tiers (spec section 2):
///   Quality  1.0x / vsync / full iterations      — AC, CPU < 15%
///   Eco      0.75x / 30fps / -40% iterations     — CPU 15-40% or battery
///   Legacy   0.5x  / 15fps / simplified          — CPU > 40% or low memory
///   Always   user-set knobs (config Quality + TargetFps)
///   Paused   0 fps                                — Phase A OCCLUDED/DEGRADED
///
/// Hysteresis: one tier step per 8s (EWMA + min dwell); entering Paused is always
/// immediate; resume climbs one tier at a time. Mode Auto roams, Eco/Quality pin
/// the tier, Always holds user knobs (spec section 5 UI control).
///
/// Evidence: lite-wallpaper AdaptiveGovernor (4s GetProcessTimes, tiered render).
/// Evidence: Phase A states PAUSED_OCCLUDED / DEGRADED are consumed, never invented.
/// </summary>
public sealed class AdaptiveGovernor : IDisposable
{
    public const int SampleIntervalMs = 4000;   // 4s cadence
    public const int MinDwellMs = 8000;         // one step per 8s
    public const double CpuQualityMax = 15.0;   // % — below = Quality
    public const double CpuEcoMax = 40.0;       // % — above = Legacy
    public const long LowMemoryBytes = 200L * 1024 * 1024; // < 200 MB avail -> Legacy
    public const double EwmaAlpha = 0.5;

    private readonly object _gate = new();
    private Thread? _thread;
    private volatile bool _running;

    private QualityTier _tier = QualityTier.Quality;
    private GovernorMode _mode = GovernorMode.Auto;
    private bool _pausedByHeal;
    private double _cpuEwma = -1;
    private long _lastChangeMs;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    // Always-tier user knobs (from WallpaperConfig: Quality preset + TargetFps).
    private double _userScale = 1.0;
    private int _userFps = 60;
    private float _userQuality = 1f;

    // Levers read by the render loop at frame boundaries (written under _gate).
    private double _scale = 1.0;
    private int _fps = 60;
    private float _shaderQuality = 1f;
    private int _rgbIntervalMs = 50;   // 20fps
    private double _telemetrySeconds = 1.0;
    private double _cpuPercent;

    /// <summary>Fired on every tier transition (engine logs + status strip).</summary>
    public event Action<QualityTier>? TierChanged;

    public QualityTier Tier { get { lock (_gate) return _tier; } }
    public bool IsPaused => Tier == QualityTier.Paused;
    public GovernorMode Mode { get { lock (_gate) return _mode; } }
    public double CurrentScale { get { lock (_gate) return _scale; } }
    public int TargetFps { get { lock (_gate) return _fps; } }
    public float ShaderQuality { get { lock (_gate) return _shaderQuality; } }
    public int RgbIntervalMs { get { lock (_gate) return _rgbIntervalMs; } }
    public double TelemetrySeconds { get { lock (_gate) return _telemetrySeconds; } }
    public double CpuPercent { get { lock (_gate) return _cpuPercent; } }

    /// <summary>Status strip text, e.g. "Auto/Legacy 0.5x/15fps" (spec section 5).</summary>
    public string StatusText
    {
        get
        {
            lock (_gate)
            {
                string mode = _mode.ToString();
                if (_tier == QualityTier.Paused) return $"{mode}/Paused (Phase A)";
                return $"{mode}/{_tier} {_scale:0.##}x/{_fps}fps cpu={_cpuPercent:0.#}%";
            }
        }
    }

    // =====================================================================
    //  Lifecycle
    // =====================================================================

    public void Start()
    {
        if (_running) return;
        _running = true;
        _lastChangeMs = _clock.ElapsedMilliseconds;
        _thread = new Thread(SampleLoop) { IsBackground = true, Name = "NurAksGovernor" };
        _thread.Start();
        DebugLog.Log($"[Governor] started mode={Mode} cadence={SampleIntervalMs}ms dwell={MinDwellMs}ms");
    }

    public void Dispose()
    {
        if (!_running) return;
        _running = false;
        try { _thread?.Join(1500); } catch { /* thread gone */ }
        DebugLog.Log("[Governor] stopped");
    }

    /// <summary>UI control: Auto | Eco | Quality | Always (spec section 5).</summary>
    public void SetMode(GovernorMode mode)
    {
        lock (_gate)
        {
            if (_mode == mode) return;
            _mode = mode;
        }
        DebugLog.Log($"[Governor] event=mode mode={mode}");
        Recompute(immediate: true);
    }

    /// <summary>Always-tier user knobs from WallpaperConfig (Quality preset + TargetFps).</summary>
    public void SetUserKnobs(double scale, int fps, float quality)
    {
        lock (_gate)
        {
            _userScale = Math.Clamp(scale, 0.25, 1.0);
            _userFps = Math.Clamp(fps, 5, 240);
            _userQuality = Math.Clamp(quality, 0.1f, 1f);
        }
        Recompute(immediate: true);
    }

    /// <summary>
    /// Phase A feed: PAUSED_OCCLUDED / DEGRADED -> Paused immediately
    /// (spec: immediate jump to Paused always allowed); recovery climbs back
    /// one tier per dwell period.
    /// </summary>
    public void NotifyHealState(HealState state)
    {
        bool pause = state is HealState.PAUSED_OCCLUDED or HealState.DEGRADED;
        bool changed;
        lock (_gate)
        {
            changed = _pausedByHeal != pause;
            _pausedByHeal = pause;
        }
        if (changed)
        {
            DebugLog.Log($"[Governor] event=heal-feed state={state} paused={pause}");
            Recompute(immediate: pause); // pause immediate, resume walks up one tier
        }
    }

    // =====================================================================
    //  Sampler (4s cadence, own thread)
    // =====================================================================

    private void SampleLoop()
    {
        // First sample needs a delta window: prime the counters, then sample.
        ReadProcessCpuPercent(prime: true);
        while (_running)
        {
            for (int i = 0; i < SampleIntervalMs / 100 && _running; i++)
                Thread.Sleep(100); // interruptible sleep, no busy loop
            if (!_running) break;

            double cpu = ReadProcessCpuPercent();
            bool battery = IsOnBattery();
            bool lowMem = IsLowMemory();

            lock (_gate)
            {
                _cpuEwma = _cpuEwma < 0 ? cpu : _cpuEwma * (1 - EwmaAlpha) + cpu * EwmaAlpha;
                _cpuPercent = _cpuEwma;
            }
            DebugLog.Log($"[Governor] event=sample cpu={cpu:0.#}% ewma={CpuPercent:0.#}% " +
                         $"battery={battery} lowMem={lowMem} tier={Tier}");
            Recompute(immediate: false, battery: battery, lowMem: lowMem);
        }
    }

    /// <summary>Tier decision + hysteresis. Runs on the sampler thread (or caller).</summary>
    private void Recompute(bool immediate, bool battery = false, bool lowMem = false)
    {
        QualityTier desired;
        bool emergency;
        lock (_gate)
        {
            if (_pausedByHeal) { ApplyLocked(QualityTier.Paused); return; }

            switch (_mode)
            {
                case GovernorMode.Quality:
                    desired = QualityTier.Quality; emergency = false; break;
                case GovernorMode.Eco:
                    desired = QualityTier.Eco; emergency = false; break;
                case GovernorMode.Always:
                    desired = QualityTier.Always; emergency = false; break;
                default: // Auto — roam Quality/Eco/Legacy from CPU/power/memory
                    emergency = lowMem;
                    if (lowMem || _cpuEwma > CpuEcoMax) desired = QualityTier.Legacy;
                    else if (battery || _cpuEwma > CpuQualityMax) desired = QualityTier.Eco;
                    else desired = QualityTier.Quality;
                    break;
            }
            // Low-memory guard (spec section 4): drop to Legacy regardless of pin,
            // except an explicit Always override.
            if (lowMem && _mode != GovernorMode.Always)
            {
                desired = QualityTier.Legacy;
                emergency = true;
            }

            if (_tier == desired) return;

            // Explicit user action (mode pin / knob change / pause feed): direct jump.
            if (immediate || emergency)
            {
                ApplyLocked(desired);
                return;
            }

            // Entering Paused is always allowed (spec section 2).
            if (desired == QualityTier.Paused) { ApplyLocked(QualityTier.Paused); return; }

            bool dwellElapsed = _clock.ElapsedMilliseconds - _lastChangeMs >= MinDwellMs;

            // Resume from Paused: climb one tier at a time, starting at Legacy.
            if (_tier == QualityTier.Paused)
            {
                if (dwellElapsed) ApplyLocked(QualityTier.Legacy);
                return;
            }

            // Leaving Always (mode change back to Auto) -> direct to classified tier.
            if (_tier == QualityTier.Always || desired == QualityTier.Always)
            {
                ApplyLocked(desired);
                return;
            }

            // Roam tiers only (Quality 0 -> Eco 1 -> Legacy 2): ONE step per 8s dwell.
            if (!dwellElapsed) return;
            int cur = (int)_tier;
            int dst = (int)desired;
            int step = dst > cur ? cur + 1 : cur - 1;
            ApplyLocked((QualityTier)step);
        }
    }

    private void ApplyLocked(QualityTier next)
    {
        if (_tier == next) return;
        var prev = _tier;
        _tier = next;
        _lastChangeMs = _clock.ElapsedMilliseconds;

        switch (next)
        {
            case QualityTier.Quality:
                _scale = 1.0; _fps = 60; _shaderQuality = 1f; _rgbIntervalMs = 50; _telemetrySeconds = 1; break;
            case QualityTier.Eco:
                _scale = 0.75; _fps = 30; _shaderQuality = 0.6f; _rgbIntervalMs = 100; _telemetrySeconds = 3; break;
            case QualityTier.Legacy:
                _scale = 0.5; _fps = 15; _shaderQuality = 0.3f; _rgbIntervalMs = 200; _telemetrySeconds = 5; break;
            case QualityTier.Always:
                _scale = _userScale; _fps = _userFps; _shaderQuality = _userQuality;
                _rgbIntervalMs = 50; _telemetrySeconds = 1; break;
            case QualityTier.Paused:
                _fps = 0; break; // keep last scale/quality so resume is seamless
        }

        // Quality tier honors the configured vsync rate (60/120) instead of hard 60.
        if (next == QualityTier.Quality && _userFps > 60) _fps = _userFps;

        DebugLog.Log($"[Governor] event=tier from={prev} to={next} scale={_scale:0.##}x " +
                     $"fps={_fps} quality={_shaderQuality:0.##} rgb={_rgbIntervalMs}ms");
        TierChanged?.Invoke(next);
    }

    // =====================================================================
    //  Telemetry inputs
    // =====================================================================

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessTimes(IntPtr hProcess, out long lpCreationTime,
        out long lpExitTime, out long lpKernelTime, out long lpUserTime);

    /// <summary>Process CPU% = (kernel+user delta) / wall delta / core count (spec section 1).</summary>
    private double ReadProcessCpuPercent(bool prime = false)
    {
        long kernel, user;
        if (!GetProcessTimes(GetCurrentProcess(), out _, out _, out kernel, out user))
            return 0;
        long total = kernel + user;
        long now = Stopwatch.GetTimestamp();
        long wallDelta = now - _lastCpuStamp;
        _lastCpuStamp = now;
        long totalDelta = total - _lastCpuTotal;
        _lastCpuTotal = total;
        if (prime || wallDelta <= 0 || totalDelta < 0) return _cpuPercent < 0 ? 0 : _cpuPercent;

        double secs = (double)wallDelta / Stopwatch.Frequency;
        double cpuSecs = totalDelta / 10_000_000.0; // 100ns units
        double pct = cpuSecs / (secs * Math.Max(1, Environment.ProcessorCount)) * 100.0;
        return Math.Clamp(pct, 0, 100);
    }
    private long _lastCpuStamp;
    private long _lastCpuTotal;

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS sps);

    private static bool IsOnBattery()
    {
        try
        {
            if (GetSystemPowerStatus(out var sps)) return sps.ACLineStatus == 0;
        }
        catch { /* telemetry unavailable -> assume AC */ }
        return false;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    private static bool IsLowMemory()
    {
        try
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref m)) return (long)m.ullAvailPhys < LowMemoryBytes;
        }
        catch { /* telemetry unavailable */ }
        return false;
    }
}

/// <summary>Phase C tier (spec section 2 table).</summary>
public enum QualityTier
{
    Quality = 0,
    Eco = 1,
    Legacy = 2,
    Always = 3,
    Paused = 4
}

/// <summary>User-facing control: Auto | Eco | Quality | Always (spec section 5).</summary>
public enum GovernorMode
{
    Auto = 0,
    Eco = 1,
    Quality = 2,
    Always = 3
}

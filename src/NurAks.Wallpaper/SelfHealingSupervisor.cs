using NurAks.Common;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NurAks.Wallpaper;

/// <summary>
/// Phase A — Self-Healing Reliability Layer (spec: TAQWIN doc 20658dd9, RA014/P-005).
///
/// Components:
///   A1 Re-parent watcher   - SetWinEventHook(EVENT_OBJECT_REORDER..EVENT_SYSTEM_FOREGROUND,
///                            WINEVENT_OUTOFCONTEXT) on this supervisor's own message loop,
///                            1s debounce, re-runs the DA010 attach sequence via IHealTarget.
///   A2 Occlusion probe     - 500ms waitable-timer probe (SetTimer, no busy loop): foreground
///                            window covering the host rect -> PAUSED_OCCLUDED (frames stop).
///   A3 Recovery ladder     - 250/500/1000/2000/5000/10000/30000 ms bounded exponential;
///                            success resets to rung 0; final rung -> DEGRADED (never spin).
///   A4 Explorer restart    - OpenProcess(SYNCHRONIZE) + RegisterWaitForSingleObject instead
///                            of guessing; on signal wait for Progman (15s @250ms), re-init,
///                            full re-attach. Session lock/unlock + power resume also trigger.
///   A5 Frame-0 priming     - PrimeFrameRequested fires on start and on unlock so the engine
///                            presents frame 0 immediately (first visible frame is correct).
///   A6 Capability contract - WallpaperCapabilities below (KNOWN_LIMITATIONS-style).
///
/// Thread model: one dedicated background thread owning a message-only window. WinEvent
/// callbacks and SetTimer messages are delivered to the installing thread's queue, so the
/// hook, the probe and the ladder scheduler all run on this thread (no cross-thread marshalling).
///
/// Evidence: DA009 six z-order root causes, DA010-CP004 attach recipe, DA011 5-layer Z-order,
/// lite-wallpaper recovery ladder + 500ms occlusion probe model.
/// Evidence: GA017-CP004 "WndProc delegate must be class-level field to survive GC".
/// </summary>
public sealed class SelfHealingSupervisor : IDisposable
{
    /// <summary>Phase A A3: bounded exponential recovery ladder (ms per rung).</summary>
    public static readonly int[] LadderMs = { 250, 500, 1000, 2000, 5000, 10000, 30000 };
    public const int ProbeIntervalMs = 500;      // A2
    public const int HealDebounceMs = 1000;      // A1 storm coalescing
    public const int SchedulerTickMs = 250;      // A3/A4 tick granularity
    public const int ExplorerWaitTimeoutMs = 15000; // A4

    private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
    private const uint EVENT_OBJECT_REORDER = 0x8004;
    private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
    private const uint WT_EXECUTEONLYONCE = 0x00000008;
    private const int TIMER_PROBE = 1;
    private const int TIMER_SCHED = 2;
    private const int WM_TIMER = 0x0113;
    private const int WM_QUIT = 0x0012;
    private static readonly IntPtr HWND_MESSAGE = new(-3);

    // --- lifecycle ---
    private Thread? _thread;
    private volatile bool _running;
    private uint _threadId;
    private IntPtr _hwnd;
    private IntPtr _hook;
    private IntPtr _hook2;   // A1: second narrow hook (EVENT_OBJECT_REORDER)
    private nint _timerProbe;
    private nint _timerSched;

    // Delegates MUST be class-level fields (GA017-CP004: GC of WndProc delegate).
    private WinEventDelegate? _winEventProc;
    private WndProcDelegate? _wndProc;

    private readonly object _gate = new();
    private readonly List<IHealTarget> _targets = new();

    // --- state machine ---
    private HealState _state = HealState.DETACHED;
    private int _rung;
    private bool _occluded;
    private bool _healRequested;
    private long _dueTicks;                   // stopwatch ticks when next attempt is due
    private long _lastHealTicks = long.MinValue;
    private long _lastReorderTicks;
    private readonly Stopwatch _clock = Stopwatch.StartNew();

    // --- A4 explorer watch ---
    private IntPtr _explorerProcess = IntPtr.Zero;
    private WaitOrTimerCallback? _explorerWaitProc;   // kept alive for RegisterWaitForSingleObject
    private IntPtr _explorerWait = IntPtr.Zero;       // wait object returned by RegisterWaitForSingleObject
    private volatile bool _explorerDied;
    private int _explorerPid;
    private long _explorerDeadlineTicks;

    // --- A5 priming ---
    private volatile bool _primePending = true;

    /// <summary>Fired on every state transition (engine logs + status strip consume this).</summary>
    public event Action<HealState>? StateChanged;

    /// <summary>Fired when frame 0 must be presented now (start / unlock / resume).</summary>
    public event Action? PrimeFrameRequested;

    public HealState State { get { lock (_gate) return _state; } }
    public int CurrentRung => _rung;
    public bool IsOccluded { get { lock (_gate) return _occluded; } }

    /// <summary>A6 capability contract — shipped KNOWN_LIMITATIONS-style text.</summary>
    public static class WallpaperCapabilities
    {
        public const string Contract = "NurAks.SelfHealing/v1";
        public const string Supported = "Windows 10/11 x64, <=2 SDR displays <=3840x2160, Raised + Classic topologies, per-monitor attach";
        public const string GracefulFallback = "HDR / >2 outputs / Span-fit -> static wallpaper + tray notice (never a broken overlay)";
        public const string Unverified = "S3/Modern Standby transitions, exotic GPU drivers -> documented; recovery ladder handles at runtime";
    }

    // =====================================================================
    //  Lifecycle
    // =====================================================================

    public void Start(IEnumerable<IHealTarget> targets)
    {
        lock (_gate)
        {
            _targets.Clear();
            _targets.AddRange(targets);
        }
        if (_running) return;
        _running = true;
        _thread = new Thread(Loop) { IsBackground = true, Name = "NurAksHealLoop" };
        _thread.Start();
        DebugLog.Log($"[Heal] supervisor started targets={targets.Count()} contract={WallpaperCapabilities.Contract}");
    }

    public void Dispose()
    {
        if (!_running) return;
        _running = false;
        try
        {
            if (_threadId != 0) PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _thread?.Join(2000);
        }
        catch { /* thread already gone */ }

        try
        {
            Microsoft.Win32.SystemEvents.SessionSwitch -= OnSessionSwitch;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        }
        catch { /* SystemEvents not available in this host */ }

        if (_explorerWait != IntPtr.Zero)
        {
            try { UnregisterWait(_explorerWait); } catch { /* already gone */ }
            _explorerWait = IntPtr.Zero;
        }
        if (_explorerProcess != IntPtr.Zero)
        {
            CloseHandle(_explorerProcess);
            _explorerProcess = IntPtr.Zero;
        }
        DebugLog.Log("[Heal] supervisor stopped");
    }

    // =====================================================================
    //  A1 — message loop thread (hook + timers live here)
    // =====================================================================

    private void Loop()
    {
        _threadId = GetCurrentThreadId();
        try
        {
            _wndProc = WndProc;
            string cls = "NurAksHeal_" + Guid.NewGuid().ToString("N")[..8];
            var wc = new WNDCLASSEX
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
                hInstance = GetModuleHandle(IntPtr.Zero),
                lpszClassName = cls
            };
            RegisterClassEx(ref wc);
            _hwnd = CreateWindowEx(0, cls, "NurAksHeal", 0, 0, 0, 0, 0,
                HWND_MESSAGE, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
            if (_hwnd == IntPtr.Zero)
            {
                DebugLog.Log($"[Heal] ERROR: message-only window creation failed: {Marshal.GetLastWin32Error()}");
                return;
            }

            // A1: re-parent watcher — out-of-context, delivered to THIS thread's queue.
            // Evidence (RA014 live desktop run): EVENT_OBJECT_REORDER (0x8004) > EVENT_SYSTEM_FOREGROUND
            // (0x0003), so the original single hook passed an inverted min/max range and
            // SetWinEventHook failed outright ("A1 watcher inactive"). Two narrow hooks cover
            // both signals without subscribing to every event in between.
            _winEventProc = OnWinEvent;
            _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero, _winEventProc, 0, 0, WINEVENT_OUTOFCONTEXT);
            _hook2 = SetWinEventHook(EVENT_OBJECT_REORDER, EVENT_OBJECT_REORDER,
                IntPtr.Zero, _winEventProc, 0, 0, WINEVENT_OUTOFCONTEXT);
            if (_hook == IntPtr.Zero || _hook2 == IntPtr.Zero)
                DebugLog.Log($"[Heal] WARN: SetWinEventHook failed " +
                             $"(A1 watcher partial: foreground={_hook != IntPtr.Zero}, reorder={_hook2 != IntPtr.Zero})");

            // A2 probe (500ms) + A3/A4 scheduler (250ms) — waitable timers, never a busy loop.
            _timerProbe = SetTimer(_hwnd, TIMER_PROBE, ProbeIntervalMs, IntPtr.Zero);
            _timerSched = SetTimer(_hwnd, TIMER_SCHED, SchedulerTickMs, IntPtr.Zero);

            WatchExplorer();
            try
            {
                Microsoft.Win32.SystemEvents.SessionSwitch += OnSessionSwitch;   // A4 lock/unlock
                Microsoft.Win32.SystemEvents.PowerModeChanged += OnPowerModeChanged; // A4 resume
            }
            catch (Exception ex)
            {
                DebugLog.Log($"[Heal] WARN: SystemEvents unavailable ({ex.GetType().Name}); lock/resume triggers off");
            }

            // Initial assessment: attached targets -> ATTACHED, broken ones -> ladder.
            AssessAndSchedule("start");
            if (_primePending)
            {
                _primePending = false;
                PrimeFrameRequested?.Invoke(); // A5
            }

            // Pump messages until Dispose posts WM_QUIT.
            while (_running && GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessage(ref msg);
            }
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[Heal] ERROR: loop crashed: {ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            if (_timerProbe != 0) { KillTimer(_hwnd, TIMER_PROBE); _timerProbe = 0; }
            if (_timerSched != 0) { KillTimer(_hwnd, TIMER_SCHED); _timerSched = 0; }
            if (_hook != IntPtr.Zero) { UnhookWinEvent(_hook); _hook = IntPtr.Zero; }
            if (_hook2 != IntPtr.Zero) { UnhookWinEvent(_hook2); _hook2 = IntPtr.Zero; }
            if (_hwnd != IntPtr.Zero) { DestroyWindow(_hwnd); _hwnd = IntPtr.Zero; }
        }
    }

    // Keep delegates alive on the heap (class-level fields, GA017-CP004).
    private delegate IntPtr WinEventDelegate(IntPtr hWinEventHook, uint eventType,
        IntPtr hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);
    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private IntPtr OnWinEvent(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
        int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
    {
        try
        {
            // Only care about desktop-level reorders (idObject == OBJID_WINDOW).
            if (idObject != 0) return IntPtr.Zero;
            _lastReorderTicks = _clock.ElapsedMilliseconds;

            // A1 debounce: storms coalesce into one heal per 1s window.
            bool due = _clock.ElapsedMilliseconds - _lastHealTicks >= HealDebounceMs;
            RequestHeal("A1-reorder", external: false, force: due);
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[Heal] WARN: WinEvent handler: {ex.Message}");
        }
        return IntPtr.Zero;
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case WM_TIMER:
                if (wParam == TIMER_PROBE) ProbeOcclusion();          // A2
                else if (wParam == TIMER_SCHED) Tick();               // A3/A4
                return IntPtr.Zero;
        }
        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    // =====================================================================
    //  A2 — occlusion probe
    // =====================================================================

    private void ProbeOcclusion()
    {
        List<IHealTarget> targets;
        lock (_gate) targets = _targets.ToList();
        if (targets.Count == 0) return;

        bool unhealthy = false;
        foreach (var t in targets)
        {
            try { if (!t.IsHealthy()) unhealthy = true; }
            catch { unhealthy = true; }
        }
        if (unhealthy)
        {
            // Broken attachment is a heal trigger, not an occlusion — but never
            // restart an in-flight ladder (A3) and never spin once DEGRADED.
            bool schedule;
            lock (_gate) schedule = _state != HealState.HEALING && !_healRequested;
            if (schedule) RequestHeal("A2-unhealthy", external: false);
        }

        bool occluded = false;
        IntPtr fg = GetForegroundWindow();
        if (fg != IntPtr.Zero && !IsIconic(fg) && IsWindowVisible(fg) && !IsShellWindow(fg))
        {
            foreach (var t in targets)
            {
                if (GetWindowRect(t.HostHwnd, out RECT host) &&
                    GetWindowRect(fg, out RECT top))
                {
                    long hostArea = Math.Max(1, (long)(host.Right - host.Left) * (host.Bottom - host.Top));
                    long interW = Math.Max(0, Math.Min(host.Right, top.Right) - Math.Max(host.Left, top.Left));
                    long interH = Math.Max(0, Math.Min(host.Bottom, top.Bottom) - Math.Max(host.Top, top.Top));
                    // >= 90% coverage of the host rect by a visible non-shell window
                    if (interW * interH * 10 >= hostArea * 9) { occluded = true; break; }
                }
            }
        }
        // Host window hidden entirely also counts as occluded.
        foreach (var t in targets)
        {
            if (!IsWindowVisible(t.HostHwnd)) { occluded = true; break; }
        }

        lock (_gate)
        {
            // DEGRADED recovery: if every target reports healthy again (desktop
            // healed itself), leave DEGRADED without waiting for an external event.
            if (!unhealthy && _state == HealState.DEGRADED)
            {
                _rung = 0;
                SetStateLocked(occluded ? HealState.PAUSED_OCCLUDED : HealState.ATTACHED, "A2-recovered");
            }
            if (occluded == _occluded) return;
            _occluded = occluded;
            if (occluded) SetStateLocked(HealState.PAUSED_OCCLUDED, "A2-occluded");
            else if (_state == HealState.PAUSED_OCCLUDED) SetStateLocked(HealState.ATTACHED, "A2-visible");
        }
        DebugLog.Log($"[Heal] event=occlusion occluded={occluded}");
    }

    private static bool IsShellWindow(IntPtr hwnd)
    {
        var sb = new System.Text.StringBuilder(64);
        if (!GetClassName(hwnd, sb, sb.Capacity)) return false;
        string cls = sb.ToString();
        return cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"
            or "Windows.UI.Core.CoreWindow" or "NotifyIconOverflowWindow";
    }

    // =====================================================================
    //  A3 — recovery ladder + A4 — explorer/session/power triggers
    // =====================================================================

    /// <summary>
    /// Schedules a heal attempt. external=true restarts the ladder at rung 0
    /// (new world event), internal attempts continue up the ladder.
    /// force=false respects the 1s A1 debounce window.
    /// </summary>
    private void RequestHeal(string reason, bool external, bool force = true)
    {
        lock (_gate)
        {
            // A3 ceiling: once DEGRADED, internal triggers (probe/debounce) never
            // spin the ladder again — only external events may restart it at rung 0.
            if (_state == HealState.DEGRADED && !external) return;
            if (external) { _rung = 0; }
            if (_healRequested && !force) return; // coalesced (A1 storm)
            _healRequested = true;
            long now = _clock.ElapsedMilliseconds;
            long wait = external ? 0 : Math.Max(0, HealDebounceMs - (now - _lastHealTicks));
            _dueTicks = Math.Max(_dueTicks, now + wait);
        }
        DebugLog.Log($"[Heal] event=heal-requested reason={reason} external={external}");
    }

    /// <summary>A4: explorer exited -> wait for Progman (15s @ scheduler tick) -> re-attach.</summary>
    private void Tick()
    {
        // A4 explorer-restart processing (bounded, non-blocking per tick).
        if (_explorerDied)
        {
            long now = _clock.ElapsedMilliseconds;
            if (FindWindow("Progman", null) == IntPtr.Zero)
            {
                if (_explorerDeadlineTicks == 0) _explorerDeadlineTicks = now + ExplorerWaitTimeoutMs;
                if (now < _explorerDeadlineTicks) return; // still waiting, keep probing next tick
                DebugLog.Log("[Heal] event=explorer-restart-timeout (Progman not back within 15s)");
            }
            _explorerDied = false;
            _explorerDeadlineTicks = 0;
            DebugLog.Log("[Heal] event=explorer-restart-detected -> full re-attach");
            WatchExplorer(); // new explorer pid
            RequestHeal("A4-explorer-restart", external: true);
        }

        // Due ladder attempt?
        bool due = false;
        lock (_gate)
        {
            if (_healRequested && _clock.ElapsedMilliseconds >= _dueTicks)
            {
                _healRequested = false;
                _lastHealTicks = _clock.ElapsedMilliseconds;
                due = true;
            }
        }
        if (due) TryHeal();
    }

    private void TryHeal()
    {
        List<IHealTarget> targets;
        lock (_gate) targets = _targets.ToList();

        SetState(HealState.HEALING, $"attempt-rung{_rung}");
        bool allOk = true;
        int failed = 0;
        foreach (var t in targets)
        {
            try
            {
                if (t.IsHealthy()) continue;
                if (!t.Reattach()) { allOk = false; failed++; }
            }
            catch (Exception ex)
            {
                allOk = false; failed++;
                DebugLog.Log($"[Heal] event=target-exception {ex.GetType().Name}: {ex.Message}");
            }
        }

        if (allOk)
        {
            lock (_gate) { _rung = 0; }
            SetState(IsOccludedNow() ? HealState.PAUSED_OCCLUDED : HealState.ATTACHED, "heal-ok");
            DebugLog.Log($"[Heal] event=heal result=ok rung=0 targets={targets.Count}");
        }
        else
        {
            int rung;
            lock (_gate) rung = _rung;
            DebugLog.Log($"[Heal] event=heal result=fail rung={rung} failed={failed}/{targets.Count} " +
                         $"nextInMs={(rung < LadderMs.Length ? LadderMs[Math.Min(rung, LadderMs.Length - 1)] : 0)}");

            if (rung >= LadderMs.Length - 1)
            {
                // A3 ceiling: static wallpaper visible, runtime alive, never spin, never crash.
                SetState(HealState.DEGRADED, "ladder-exhausted");
                return;
            }
            lock (_gate)
            {
                _rung = rung + 1;
                _dueTicks = _clock.ElapsedMilliseconds + LadderMs[_rung];
                _healRequested = true;
            }
        }
    }

    private bool IsOccludedNow() { lock (_gate) return _occluded; }

    /// <summary>
    /// Public heal trigger (tray "repair now" action, Phase B runtime command,
    /// and the Phase A smoke test). external=true restarts the ladder at rung 0.
    /// </summary>
    public void ForceHeal(string reason = "manual") => RequestHeal(reason, external: true);

    /// <summary>A4 initial/periodic assessment.</summary>
    private void AssessAndSchedule(string reason)
    {
        List<IHealTarget> targets;
        lock (_gate) targets = _targets.ToList();
        bool anyBroken = targets.Any(t => { try { return !t.IsHealthy(); } catch { return true; } });
        if (anyBroken) RequestHeal(reason, external: true);
        else SetState(HealState.ATTACHED, reason);
    }

    private void WatchExplorer()
    {
        try
        {
            var p = Process.GetProcessesByName("explorer").FirstOrDefault();
            if (p == null)
            {
                DebugLog.Log("[Heal] WARN: no explorer process found (A4 watch inactive)");
                return;
            }
            _explorerPid = p.Id;
            IntPtr h = OpenProcess(0x00100000 /*SYNCHRONIZE*/, false, p.Id);
            if (h == IntPtr.Zero)
            {
                DebugLog.Log($"[Heal] WARN: OpenProcess(explorer {p.Id}) failed: {Marshal.GetLastWin32Error()}");
                return;
            }
            if (_explorerProcess != IntPtr.Zero) CloseHandle(_explorerProcess);
            _explorerProcess = h;
            if (_explorerWait != IntPtr.Zero) { try { UnregisterWait(_explorerWait); } catch { } _explorerWait = IntPtr.Zero; }
            // A4: wait on the process HANDLE instead of guessing.
            _explorerWaitProc ??= OnExplorerExited;
            if (!RegisterWaitForSingleObject(out _explorerWait, h, _explorerWaitProc,
                    IntPtr.Zero, 0xFFFFFFFF, WT_EXECUTEONLYONCE))
            {
                DebugLog.Log($"[Heal] WARN: RegisterWaitForSingleObject failed: {Marshal.GetLastWin32Error()}");
                return;
            }
            DebugLog.Log($"[Heal] event=explorer-watch pid={p.Id}");
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[Heal] WARN: WatchExplorer: {ex.Message}");
        }
    }

    private void OnExplorerExited(IntPtr lpParameter, byte timerOrWaitFired)
    {
        if (timerOrWaitFired == 0) return;   // wait timed out — not an exit signal
        _explorerDied = true;
        DebugLog.Log($"[Heal] event=explorer-exit pid={_explorerPid}");
    }

    private void OnSessionSwitch(object sender, Microsoft.Win32.SessionSwitchEventArgs e)
    {
        // A4 lock/unlock + A5 unlock priming.
        if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionUnlock ||
            e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLogon)
        {
            DebugLog.Log($"[Heal] event=session reason={e.Reason}");
            _primePending = true;
            PrimeFrameRequested?.Invoke();               // A5: frame 0 on unlock
            RequestHeal("A4-session-unlock", external: true);
        }
        else if (e.Reason == Microsoft.Win32.SessionSwitchReason.SessionLock)
        {
            DebugLog.Log("[Heal] event=session reason=SessionLock");
        }
    }

    private void OnPowerModeChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
    {
        if (e.Mode == Microsoft.Win32.PowerModes.Resume)
        {
            DebugLog.Log("[Heal] event=power resume");
            PrimeFrameRequested?.Invoke();               // A5: frame 0 after resume
            RequestHeal("A4-power-resume", external: true);
        }
    }

    // =====================================================================
    //  State machine (spec section 2): DETACHED -> ATTACHING -> ATTACHED ->
    //  (PAUSED_OCCLUDED | HEALING(rungrung)) -> DEGRADED -> ATTACHING ...
    // =====================================================================

    private void SetState(HealState next, string reason)
    {
        lock (_gate) SetStateLocked(next, reason);
    }

    private void SetStateLocked(HealState next, string reason)
    {
        if (_state == next) return;
        var prev = _state;
        _state = next;
        int rung = _rung;
        // All transitions emit a structured event (spec section 2).
        DebugLog.Log($"[Heal] event=state from={prev} to={next} reason={reason} rung={rung}");
        StateChanged?.Invoke(next);
    }

    // =====================================================================
    //  Win32
    // =====================================================================

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int pt_x; public int pt_y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
    {
        public uint cbSize, style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground;
        public string? lpszMenuName;
        public string? lpszClassName;
        public IntPtr hIconSm;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName,
        uint dwStyle, int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern bool PostThreadMessage(uint idThread, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint SetTimer(IntPtr hWnd, nint nIDEvent, uint uElapse, IntPtr lpTimerFunc);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool KillTimer(IntPtr hWnd, nint nIDEvent);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
        WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWinEvent(IntPtr hWinEventHook);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    // RegisterWaitForSingleObject lives in kernel32.dll — declaring it against user32.dll
    // threw EntryPointNotFoundException at runtime and silently disabled the A4 explorer watch
    // (RA014 live run: "[Heal] WARN: WatchExplorer: Unable to find an entry point ...").
    // The FIRST parameter is PHANDLE (out) — the callee writes the new wait handle there.
    // Declaring it as a plain in-parameter made the native call write an 8-byte handle to the
    // explorer process HANDLE value, i.e. a bogus address -> AccessViolationException.
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool RegisterWaitForSingleObject(out IntPtr phNewWaitObject, IntPtr hHandle,
        WaitOrTimerCallback lpCallback, IntPtr Context, uint dwMilliseconds, uint dwFlags);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UnregisterWait(IntPtr WaitHandle);

    // Native: VOID CALLBACK WaitOrTimerCallback(PVOID lpParameter, BOOLEAN TimerOrWaitFired).
    // BOOLEAN is ONE byte and TRUE means "the wait was signaled" — declaring it as a 4-byte
    // bool read neighbouring register garbage, and the old body treated the flag as "timedOut"
    // (inverted), so OnExplorerExited always returned early and A4 never fired (RA014 live run:
    // explorer killed, no "[Heal] event=explorer-exit" ever logged).
    private delegate void WaitOrTimerCallback(IntPtr lpParameter, byte timerOrWaitFired);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(IntPtr lpModuleName);
}

/// <summary>
/// Phase A A1: a healable desktop-attachment target (one per monitor HWND).
/// DesktopLayerHost implements this; the supervisor re-runs the DA010 sequence
/// through Reattach() when IsHealthy() goes false.
/// </summary>
public interface IHealTarget
{
    IntPtr HostHwnd { get; }
    bool IsHealthy();
    bool Reattach();
}

/// <summary>Phase A state machine states (spec section 2).</summary>
public enum HealState
{
    DETACHED,
    ATTACHING,
    ATTACHED,
    PAUSED_OCCLUDED,
    HEALING,
    DEGRADED
}

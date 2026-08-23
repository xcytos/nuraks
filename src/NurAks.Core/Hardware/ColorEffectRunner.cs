using System.Diagnostics;
using NurAks.Common.Effects;

namespace NurAks.Core.Hardware;

/// <summary>
/// Drives a keyboard color effect: computes frames at 20 fps via
/// <see cref="ColorEffectEngine"/> and pushes each frame through an async sender
/// (typically <c>HardwareThemeClient.SetColorAsync</c>).
/// </summary>
public sealed class ColorEffectRunner : IDisposable
{
    private readonly object _gate = new();
    private readonly Func<ColorFrame, CancellationToken, Task> _send;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private Stopwatch _clock = new();

    private ColorEffectType _type = ColorEffectType.Static;
    private byte _r = 255, _g = 0, _b = 0;
    private double _speed = 1.0;

    public bool IsRunning { get; private set; }

    /// <summary>Raised on the loop thread for every computed frame (UI preview should marshal).</summary>
    public event Action<ColorFrame>? FrameComputed;

    public ColorEffectRunner(Func<ColorFrame, CancellationToken, Task> send)
    {
        _send = send ?? throw new ArgumentNullException(nameof(send));
    }

    public void Start(ColorEffectType type, byte r, byte g, byte b, double speed = 1.0)
    {
        lock (_gate)
        {
            _type = type;
            _r = r; _g = g; _b = b;
            _speed = speed;
            if (IsRunning) return;
            IsRunning = true;
            _cts = new CancellationTokenSource();
            _clock = Stopwatch.StartNew();
            _loop = Task.Run(() => RunAsync(_cts.Token));
        }
    }

    /// <summary>Changes parameters live without restarting the loop.</summary>
    public void Update(ColorEffectType type, byte r, byte g, byte b, double speed)
    {
        lock (_gate)
        {
            _type = type;
            _r = r; _g = g; _b = b;
            _speed = speed;
        }
    }

    public async Task StopAsync()
    {
        Task? loop;
        lock (_gate)
        {
            if (!IsRunning) return;
            IsRunning = false;
            _cts?.Cancel();
            loop = _loop;
        }
        if (loop != null)
        {
            try { await loop.ConfigureAwait(false); } catch { /* cancelled */ }
        }
        lock (_gate)
        {
            _cts?.Dispose();
            _cts = null;
            _loop = null;
        }
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(ColorEffectEngine.FrameIntervalMs));
        try
        {
            while (!token.IsCancellationRequested && await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                ColorFrame frame;
                lock (_gate)
                {
                    var t = _clock.Elapsed.TotalSeconds;
                    frame = ColorEffectEngine.ComputeFrame(_type, t, _r, _g, _b, _speed);
                }

                FrameComputed?.Invoke(frame);
                await _send(frame, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch { /* transport errors: keep session alive; caller can Stop/Restart */ }
    }

    public void Dispose()
    {
        StopAsync().GetAwaiter().GetResult();
    }
}

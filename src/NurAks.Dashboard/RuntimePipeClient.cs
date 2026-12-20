using System.IO.Pipes;
using System.Text.Json;
using NurAks.Common;
using NurAks.Common.Models;
using NurAks.Runtime; // contract v1 envelope/codec (Phase B M1)

namespace NurAks.Dashboard;

/// <summary>
/// Phase B M1 (spec 0212eb3c): Dashboard-side client for the Runtime named pipe
/// (\\.\pipe\nuraks-runtime, length-prefixed UTF-8 JSON, contract v1).
///
/// Connect-on-start with a 500 ms retry budget: if NurAks.Runtime is not
/// running the Dashboard degrades gracefully — every push is a no-op and the
/// local engine keeps working exactly as before (no regression until the M3
/// engine handoff). One in-flight request at a time (SemaphoreSlim); a broken
/// pipe marks the client disconnected and the next push lazily reconnects
/// within the same 500 ms budget.
/// </summary>
public sealed class RuntimePipeClient : IDisposable
{
    public const string PipeName = "nuraks-runtime";
    public const int ConnectBudgetMs = 500;   // spec M1: 500ms retry cap
    private const int RequestTimeoutMs = 2000;

    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private NamedPipeClientStream? _pipe;
    private long _nextId;
    private volatile bool _disposed;

    /// <summary>True while a live pipe session is established.</summary>
    public bool IsConnected => _pipe?.IsConnected == true;

    /// <summary>Last connection error (diagnostics only — never thrown at callers).</summary>
    public string? LastError { get; private set; }

    /// <summary>
    /// Connect-on-start: attempts the pipe for up to 500 ms total. Never throws —
    /// returns false when the Runtime is absent (Dashboard stays standalone).
    /// </summary>
    public async Task<bool> ConnectAsync()
    {
        if (_disposed || IsConnected) return IsConnected;
        var deadline = Environment.TickCount64 + ConnectBudgetMs;
        while (Environment.TickCount64 < deadline && !_disposed)
        {
            try
            {
                var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut,
                    PipeOptions.Asynchronous);
                int remaining = (int)Math.Max(50, deadline - Environment.TickCount64);
                await pipe.ConnectAsync(remaining);
                _pipe = pipe;
                LastError = null;
                DebugLog.Log("[RuntimeClient] connected to pipe nuraks-runtime");
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                await Task.Delay(50); // brief spacing inside the 500ms budget
            }
        }
        DebugLog.Log($"[RuntimeClient] connect budget ({ConnectBudgetMs}ms) exhausted — Runtime not running");
        return false;
    }

    /// <summary>Round-trip one op. Returns the response envelope, or null when
    /// disconnected / timed out / the Runtime is absent (all non-fatal).</summary>
    public async Task<RuntimeEnvelope?> RequestAsync(string op, object? payload = null)
    {
        if (_disposed) return null;
        if (!IsConnected && !await ConnectAsync()) return null;

        await _sendGate.WaitAsync(RequestTimeoutMs);
        try
        {
            var req = new RuntimeEnvelope
            {
                Id = Interlocked.Increment(ref _nextId),
                Op = op,
                Payload = payload == null
                    ? null
                    : JsonSerializer.SerializeToElement(payload, RuntimeProtocol.JsonOptions)
            };

            using var timeout = new CancellationTokenSource(RequestTimeoutMs);
            await RuntimeProtocol.WriteMessageAsync(_pipe!, req, timeout.Token);
            var resp = await RuntimeProtocol.ReadMessageAsync(_pipe!, timeout.Token);
            if (resp == null)
            {
                DropConnection("peer closed the pipe");
                return null;
            }
            return resp;
        }
        catch (Exception ex)
        {
            DropConnection(ex.Message);
            return null;
        }
        finally
        {
            _sendGate.Release();
        }
    }

    /// <summary>apply → IPC push (contract v1). Non-fatal: returns false when the
    /// Runtime is absent — the local engine already applied the same config.</summary>
    public async Task<bool> PushApplyAsync(WallpaperConfig config)
    {
        var resp = await RequestAsync("apply", config);
        if (resp?.Ok == true) { DebugLog.Log("[RuntimeClient] apply pushed over IPC"); return true; }
        if (resp != null) DebugLog.Log($"[RuntimeClient] apply rejected: {resp.Error}");
        return false;
    }

    /// <summary>preview → preview IPC (pattern selection drives the preview).</summary>
    public async Task<bool> PushPreviewAsync(string patternId, IReadOnlyDictionary<string, float>? parameters = null)
    {
        var resp = await RequestAsync("preview", new { patternId, parameters });
        return resp?.Ok == true;
    }

    public async Task<bool> PauseAsync() => (await RequestAsync("pause"))?.Ok == true;
    public async Task<bool> ResumeAsync() => (await RequestAsync("resume"))?.Ok == true;
    public async Task<bool> SetTierAsync(string tier) =>
        (await RequestAsync("set_tier", new { tier }))?.Ok == true;

    /// <summary>Graceful Runtime shutdown (M1 gate). The Runtime acks before stopping.</summary>
    public async Task<bool> ShutdownAsync() => (await RequestAsync("shutdown"))?.Ok == true;

    private void DropConnection(string reason)
    {
        LastError = reason;
        try { _pipe?.Dispose(); } catch { /* already gone */ }
        _pipe = null;
        DebugLog.Log($"[RuntimeClient] connection dropped: {reason}");
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DropConnection("client disposed");
        _sendGate.Dispose();
    }
}

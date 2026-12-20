using System.IO.Pipes;
using System.Diagnostics;
using System.Text.Json;
using NurAks.Common;
using NurAks.Common.Models;

namespace NurAks.Runtime;

/// <summary>
/// Phase B M1 (spec 0212eb3c): named-pipe server for the length-prefixed JSON
/// contract. Owns nothing persistent — validates and acknowledges apply/preview
/// payloads, tracks pause/resume/set_tier state, and answers status.
///
/// Loopback-only: NamedPipeServerStream with CurrentUserOnly (pipe ACL limited
/// to the current user; named pipes never leave the machine anyway). One accept
/// loop, one handler task per connected client, max 4 concurrent instances.
/// Engine hosting arrives in M3 — until then Engine reports "detached".
///
/// Shutdown paths: the `shutdown` op, Program's Ctrl+C/AppDomain exit, or
/// Dispose — all funnel through <see cref="StopAsync"/> (graceful: no
/// Thread.Abort, in-flight request completes first).
/// </summary>
public sealed class RuntimePipeServer : IAsyncDisposable
{
    private readonly CancellationTokenSource _cts = new();
    private readonly Stopwatch _uptime = Stopwatch.StartNew();
    private Task? _acceptLoop;
    private volatile bool _stopping;

    // Shared session state (contract v1 ops mutate these; guarded by _stateGate).
    private readonly object _stateGate = new();
    private bool _paused;
    private string _tier = "Quality";
    private string? _lastApply;
    private string? _lastPreview;
    private int _clients;

    /// <summary>Fired when a client requests `shutdown` (Program exits gracefully).</summary>
    public event Action? ShutdownRequested;

    public bool Paused { get { lock (_stateGate) return _paused; } }
    public string Tier { get { lock (_stateGate) return _tier; } }
    public int ConnectedClients => Volatile.Read(ref _clients);

    /// <summary>Start accepting connections (returns once the listener is armed).</summary>
    public void Start()
    {
        _acceptLoop = Task.Run(AcceptLoopAsync);
        DebugLog.Log("[Runtime] pipe server started pipe=nuraks-runtime contract=v1");
    }

    private async Task AcceptLoopAsync()
    {
        while (!_cts.IsCancellationRequested)
        {
            NamedPipeServerStream? pipe = null;
            try
            {
                pipe = new NamedPipeServerStream(
                    RuntimeProtocol.PipeName,
                    PipeDirection.InOut,
                    maxNumberOfServerInstances: 4,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

                await pipe.WaitForConnectionAsync(_cts.Token);
                var connected = pipe;
                pipe = null; // ownership moves to the handler task

                _ = Task.Run(() => HandleClientAsync(connected), _cts.Token);
            }
            catch (OperationCanceledException) { break; }
            catch (IOException ex)
            {
                DebugLog.Log($"[Runtime] accept error: {ex.Message}");
                if (_stopping) break;
                await Task.Delay(250, _cts.Token).ContinueWith(_ => { }); // brief backoff
            }
            finally
            {
                pipe?.Dispose();
            }
        }
        DebugLog.Log("[Runtime] accept loop exited");
    }

    private async Task HandleClientAsync(NamedPipeServerStream pipe)
    {
        int clientNo = Interlocked.Increment(ref _clients);
        DebugLog.Log($"[Runtime] client #{clientNo} connected");
        try
        {
            using (pipe)
            {
                while (pipe.IsConnected && !_cts.IsCancellationRequested)
                {
                    RuntimeEnvelope? req;
                    try
                    {
                        req = await RuntimeProtocol.ReadMessageAsync(pipe, _cts.Token);
                    }
                    catch (InvalidDataException ex)
                    {
                        // Framing violation: report then drop the connection.
                        await TryWriteAsync(pipe, new RuntimeEnvelope
                        {
                            Id = 0, Op = "framing", Ok = false, Error = ex.Message
                        });
                        break;
                    }
                    if (req == null) break; // clean EOF

                    var resp = Dispatch(req);

                    // shutdown: ack first, then stop — the client sees a clean reply.
                    if (req.Op == "shutdown")
                    {
                        await TryWriteAsync(pipe, resp);
                        _ = Task.Run(async () =>
                        {
                            await Task.Delay(50); // let the write flush
                            ShutdownRequested?.Invoke();
                        });
                        break;
                    }

                    await TryWriteAsync(pipe, resp);
                }
            }
        }
        catch (IOException ex) { DebugLog.Log($"[Runtime] client #{clientNo} dropped: {ex.Message}"); }
        catch (OperationCanceledException) { }
        finally
        {
            Interlocked.Decrement(ref _clients);
            DebugLog.Log($"[Runtime] client #{clientNo} disconnected");
        }
    }

    /// <summary>Validate + apply one request; never throws (errors become Ok=false).</summary>
    private RuntimeEnvelope Dispatch(RuntimeEnvelope req)
    {
        var resp = new RuntimeEnvelope { Id = req.Id, Op = req.Op };
        try
        {
            if (req.V != RuntimeProtocol.ProtocolVersion)
            {
                resp.Ok = false;
                resp.Error = $"Unsupported contract version {req.V} (server serves {RuntimeProtocol.ProtocolVersion})";
                return resp;
            }

            switch (req.Op)
            {
                case "hello":
                    resp.Ok = true;
                    resp.Payload = ToElement(new HelloPayload { Pid = Environment.ProcessId });
                    break;

                case "status":
                    resp.Ok = true;
                    lock (_stateGate)
                    {
                        resp.Payload = ToElement(new StatusPayload
                        {
                            Paused = _paused,
                            QualityTier = _tier,
                            LastApply = _lastApply,
                            LastPreview = _lastPreview,
                            ConnectedClients = Math.Max(0, ConnectedClients),
                            UptimeMs = _uptime.ElapsedMilliseconds
                        });
                    }
                    break;

                case "apply":
                    // Validate: must deserialize as a real WallpaperConfig (Common).
                    if (req.Payload == null || req.Payload.Value.ValueKind == System.Text.Json.JsonValueKind.Undefined)
                    {
                        resp.Ok = false; resp.Error = "apply requires a config payload";
                        break;
                    }
                    try
                    {
                        _ = JsonSerializer.Deserialize<WallpaperConfig>(
                                req.Payload.Value.GetRawText(), RuntimeProtocol.JsonOptions)
                            ?? throw new InvalidOperationException("null config");
                    }
                    catch (Exception ex)
                    {
                        resp.Ok = false;
                        resp.Error = $"invalid config payload: {ex.Message}";
                        break;
                    }
                    lock (_stateGate) _lastApply = req.Payload.Value.GetRawText();
                    resp.Ok = true;
                    resp.Payload = ToElement(new { stored = true, note = "engine attach at M3" });
                    DebugLog.Log("[Runtime] op=apply stored (engine detached until M3)");
                    break;

                case "preview":
                    if (req.Payload == null || req.Payload.Value.ValueKind == System.Text.Json.JsonValueKind.Undefined)
                    {
                        resp.Ok = false; resp.Error = "preview requires a payload";
                        break;
                    }
                    lock (_stateGate) _lastPreview = req.Payload.Value.GetRawText();
                    resp.Ok = true;
                    resp.Payload = ToElement(new { stored = true });
                    DebugLog.Log("[Runtime] op=preview stored");
                    break;

                case "pause":
                    lock (_stateGate) _paused = true;
                    resp.Ok = true;
                    resp.Payload = ToElement(new { paused = true });
                    break;

                case "resume":
                    lock (_stateGate) _paused = false;
                    resp.Ok = true;
                    resp.Payload = ToElement(new { paused = false });
                    break;

                case "set_tier":
                {
                    // Contract v1 tier names (mirror of Wallpaper's QualityTier —
                    // the Runtime does not reference the Wallpaper assembly).
                    string[] validTiers = { "Quality", "Eco", "Legacy", "Always", "Paused" };
                    string? tier = req.Payload?.GetProperty("tier").GetString();
                    if (tier == null || !validTiers.Contains(tier, StringComparer.OrdinalIgnoreCase))
                    {
                        resp.Ok = false;
                        resp.Error = "set_tier requires payload { tier: Quality|Eco|Legacy|Always|Paused }";
                        break;
                    }
                    string canonical = validTiers.First(t =>
                        string.Equals(t, tier, StringComparison.OrdinalIgnoreCase));
                    lock (_stateGate) _tier = canonical;
                    resp.Ok = true;
                    resp.Payload = ToElement(new { tier = _tier });
                    DebugLog.Log($"[Runtime] op=set_tier tier={_tier}");
                    break;
                }

                case "shutdown":
                    resp.Ok = true;
                    resp.Payload = ToElement(new { stopping = true });
                    DebugLog.Log("[Runtime] op=shutdown received — graceful stop");
                    break;

                default:
                    resp.Ok = false;
                    resp.Error = $"unknown op '{req.Op}' (contract v1: hello|status|apply|preview|pause|resume|set_tier|shutdown)";
                    break;
            }
        }
        catch (Exception ex)
        {
            resp.Ok = false;
            resp.Error = $"{ex.GetType().Name}: {ex.Message}";
        }
        return resp;
    }

    private static System.Text.Json.JsonElement ToElement<T>(T value) =>
        System.Text.Json.JsonSerializer.SerializeToElement(value, RuntimeProtocol.JsonOptions);

    private static async Task TryWriteAsync(Stream stream, RuntimeEnvelope resp)
    {
        try { await RuntimeProtocol.WriteMessageAsync(stream, resp, CancellationToken.None); }
        catch { /* client vanished mid-reply — handler's finally cleans up */ }
    }

    /// <summary>Graceful stop: cancel accept loop, let in-flight handlers drain, dispose.</summary>
    public async Task StopAsync()
    {
        if (_stopping) return;
        _stopping = true;
        _cts.Cancel();
        if (_acceptLoop != null)
        {
            try { await _acceptLoop.WaitAsync(TimeSpan.FromSeconds(2)); }
            catch { /* accept loop wound down on its own */ }
        }
        DebugLog.Log("[Runtime] pipe server stopped gracefully");
    }

    public async ValueTask DisposeAsync() => await StopAsync();
}

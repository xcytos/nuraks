using System.Diagnostics;
using NurAks.Common;

namespace NurAks.Runtime;

/// <summary>
/// Phase B M1 entry point (spec 0212eb3c section 6):
///   --attach-debugger  block until a debugger attaches (Debug.Log feedback),
///                      then keep running.
///
/// Single-instance gate: a Global mutex — a second launch exits immediately
/// with code 2 (M1 gate: "single-instance enforced"). Graceful shutdown on
/// Ctrl+C / SIGTERM / AppDomain exit / the `shutdown` op: the pipe server
/// drains in-flight requests first (no Thread.Abort).
/// </summary>
public static class Program
{
    private const string MutexName = @"Global\NurAks.Runtime.SingleInstance";

    public static async Task<int> Main(string[] args)
    {
        bool attachDebugger = args.Any(a =>
            string.Equals(a, "--attach-debugger", StringComparison.OrdinalIgnoreCase));

        if (attachDebugger)
        {
            DebugLog.Log("[Runtime] --attach-debugger: waiting for debugger (SetCurrentDirectory safe, no console block)");
            Debugger.Log(0, "NurAks.Runtime", "[Runtime] --attach-debugger requested, waiting...\n");
            while (!Debugger.IsAttached)
                await Task.Delay(100);
            Debugger.Log(0, "NurAks.Runtime", "[Runtime] debugger attached\n");
            Debugger.Break();
        }

        using var mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        if (!createdNew)
        {
            DebugLog.Log("[Runtime] another instance is already running — exiting (code 2)");
            return 2; // M1 gate: single-instance enforced
        }

        DebugLog.Log($"[Runtime] starting pid={Environment.ProcessId} contract=v1 pipe=nuraks-runtime");
        var server = new RuntimePipeServer();

        var shutdownSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        server.ShutdownRequested += () => shutdownSignal.TrySetResult();

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true; // graceful: cancel loop, don't kill the process mid-write
            shutdownSignal.TrySetResult();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => shutdownSignal.TrySetResult();

        server.Start();
        DebugLog.Log("[Runtime] ready — waiting for clients / shutdown");

        await shutdownSignal.Task;
        await server.StopAsync();
        DebugLog.Log("[Runtime] exiting cleanly");
        return 0;
    }
}

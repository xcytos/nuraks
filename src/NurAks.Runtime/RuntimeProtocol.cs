using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NurAks.Runtime;

/// <summary>
/// Phase B contract v1 (spec 0212eb3c section 6): length-prefixed UTF-8 JSON
/// over a named pipe — no protobuf, no schema library. The prefix is a
/// little-endian Int32 byte count of the JSON body; every message is a single
/// <see cref="RuntimeEnvelope"/>.
///
/// Ops (contract v1): hello | status | apply | preview | pause | resume |
/// set_tier | shutdown. Payloads ride in <see cref="RuntimeEnvelope.Payload"/>
/// as raw JSON (deserialized per-op by the server; validated before ack).
/// </summary>
public static class RuntimeProtocol
{
    public const int ProtocolVersion = 1;
    public const string PipeName = "nuraks-runtime";
    public const int MaxMessageBytes = 4 * 1024 * 1024; // 4 MB cap (configs are KBs)

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    /// <summary>Read one length-prefixed message. Returns null on clean EOF.</summary>
    public static async Task<RuntimeEnvelope?> ReadMessageAsync(Stream stream, CancellationToken ct)
    {
        byte[] prefix = new byte[4];
        if (!await ReadExactlyAsync(stream, prefix, ct)) return null;

        int length = BitConverter.ToInt32(prefix, 0);
        if (length <= 0 || length > MaxMessageBytes)
            throw new InvalidDataException($"Invalid frame length {length} (max {MaxMessageBytes})");

        byte[] body = new byte[length];
        if (!await ReadExactlyAsync(stream, body, ct)) return null;

        return JsonSerializer.Deserialize<RuntimeEnvelope>(body, JsonOptions)
               ?? throw new InvalidDataException("Null envelope");
    }

    /// <summary>Write one length-prefixed message.</summary>
    public static async Task WriteMessageAsync(Stream stream, RuntimeEnvelope envelope, CancellationToken ct)
    {
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
        byte[] prefix = BitConverter.GetBytes(body.Length);
        await stream.WriteAsync(prefix, ct);
        await stream.WriteAsync(body, ct);
        await stream.FlushAsync(ct);
    }

    private static async Task<bool> ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int n = await stream.ReadAsync(buffer.AsMemory(read), ct);
            if (n == 0) return false; // peer closed mid-frame -> treat as disconnect
            read += n;
        }
        return true;
    }

    public static string Utf8String(byte[] bytes) => Encoding.UTF8.GetString(bytes);
}

/// <summary>Wire envelope for every request and response (contract v1).</summary>
public sealed class RuntimeEnvelope
{
    /// <summary>Contract version — 1 for this build; server rejects mismatches.</summary>
    public int V { get; set; } = RuntimeProtocol.ProtocolVersion;

    /// <summary>Client-assigned correlation id; echoed in the response.</summary>
    public long Id { get; set; }

    /// <summary>Op name: hello | status | apply | preview | pause | resume | set_tier | shutdown.</summary>
    public string Op { get; set; } = string.Empty;

    /// <summary>Request payload (raw JSON) or response payload.</summary>
    public JsonElement? Payload { get; set; }

    /// <summary>Response only: false = error, then <see cref="Error"/> carries the reason.</summary>
    public bool? Ok { get; set; }

    /// <summary>Response only: error message when Ok == false.</summary>
    public string? Error { get; set; }
}

/// <summary>hello response payload (contract v1).</summary>
public sealed class HelloPayload
{
    public string App { get; set; } = "NurAks.Runtime";
    public string Protocol { get; set; } = "nuraks-ipc/1";
    public int Version { get; set; } = RuntimeProtocol.ProtocolVersion;
    public int Pid { get; set; }
    public long StartedUnixMs { get; set; }
    /// <summary>Ops this build serves (contract v1 list above).</summary>
    public string[] Ops { get; set; } =
        { "hello", "status", "apply", "preview", "pause", "resume", "set_tier", "shutdown" };
}

/// <summary>status response payload. Engine fields stay "detached" until M3.</summary>
public sealed class StatusPayload
{
    public string Engine { get; set; } = "detached";   // M3: "attached" when host takes over
    public string HealState { get; set; } = "DETACHED";
    public string GovernorMode { get; set; } = "Auto";
    public string QualityTier { get; set; } = "Quality";
    public bool Paused { get; set; }
    public string? LastApply { get; set; }             // last accepted apply payload (JSON)
    public string? LastPreview { get; set; }           // last accepted preview payload (JSON)
    public int ConnectedClients { get; set; }
    public long UptimeMs { get; set; }
}

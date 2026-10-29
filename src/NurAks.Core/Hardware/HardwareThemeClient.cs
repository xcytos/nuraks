using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;

namespace NurAks.Core.Hardware;

/// <summary>
/// JSON-RPC 2.0 over WebSocket client for the Hardware Context Runtime.
/// Subscribes to theme.changed notifications and refreshes theme.current.
/// </summary>
public sealed class HardwareThemeClient : IHardwareThemeObserver
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly Uri _endpoint;
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _cts;
    private Task? _receiveLoop;
    private bool _disposed;

    public event Action<HardwareThemeData>? ThemeChanged;
    public event Action<bool>? ConnectionChanged;

    public bool IsConnected => _socket?.State == WebSocketState.Open;
    public HardwareThemeData CurrentTheme { get; private set; } = new();

    public HardwareThemeClient(string endpoint = "ws://localhost:9245/")
    {
        _endpoint = new Uri(endpoint);
    }

    public async Task<bool> ConnectAsync()
    {
        try
        {
            if (_socket != null && _socket.State == WebSocketState.Open)
                return true;

            _socket = new ClientWebSocket();
            _cts = new CancellationTokenSource(TimeSpan.FromSeconds(5)); // 5s timeout prevents hanging
            await _socket.ConnectAsync(_endpoint, _cts.Token);

            await RefreshThemeAsync();
            ConnectionChanged?.Invoke(true);
            _receiveLoop = Task.Run(ReceiveLoop);
            return true;
        }
        catch
        {
            _cts?.Cancel();
            _socket?.Dispose();
            _cts?.Dispose();
            _socket = null;
            _cts = null;
            ConnectionChanged?.Invoke(false);
            return false;
        }
    }

    public async Task RefreshThemeAsync()
    {
        if (_socket == null || _socket.State != WebSocketState.Open) return;
        var result = await QueryAsync("theme.current", 1);
        if (result != null)
        {
            try
            {
                using var doc = JsonDocument.Parse(result);
                if (doc.RootElement.TryGetProperty("result", out var payload))
                {
                    var data = JsonSerializer.Deserialize<HardwareThemeData>(payload.GetRawText(), JsonOptions);
                    if (data != null)
                    {
                        CurrentTheme = data;
                        ThemeChanged?.Invoke(CurrentTheme);
                    }
                }
            }
            catch { }
        }
    }

    public async Task SetColorAsync(byte r, byte g, byte b)
    {
        if (_socket == null || _socket.State != WebSocketState.Open || _cts == null) return;
        var msg = JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "theme.set",
            @params = new { r, g, b }
        });
        var bytes = Encoding.UTF8.GetBytes(msg);
        await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
    }

    /// <summary>Queries GET /health on the service host. Returns the raw JSON or null when unreachable.</summary>
    public async Task<string?> HealthCheckAsync()
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(3) };
            return await http.GetStringAsync("http://localhost:9245/health");
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _cts?.Cancel();
        _socket?.Dispose();
        _cts?.Dispose();
    }

    private async Task ReceiveLoop()
    {
        var buffer = new byte[8192];
        try
        {
            while (_socket != null && _socket.State == WebSocketState.Open)
            {
                var segment = new ArraySegment<byte>(buffer);
                using var ms = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await _socket.ReceiveAsync(segment, _cts!.Token);
                    ms.Write(buffer, 0, result.Count);
                }
                while (!result.EndOfMessage);

                var json = Encoding.UTF8.GetString(ms.ToArray());
                using var doc = JsonDocument.Parse(json);

                if (doc.RootElement.TryGetProperty("method", out var method) &&
                    method.GetString() == "theme.changed" &&
                    doc.RootElement.TryGetProperty("params", out var paramsEl))
                {
                    var data = JsonSerializer.Deserialize<HardwareThemeData>(paramsEl.GetRawText(), JsonOptions);
                    if (data != null)
                    {
                        CurrentTheme = data;
                        ThemeChanged?.Invoke(CurrentTheme);
                    }
                }
            }
        }
        catch { }
        finally
        {
            ConnectionChanged?.Invoke(false);
        }
    }

    private async Task SendAsync(string method, int id = 0)
    {
        var msg = JsonSerializer.Serialize(new { jsonrpc = "2.0", method, id });
        var bytes = Encoding.UTF8.GetBytes(msg);
        if (_socket != null && _socket.State == WebSocketState.Open && _cts != null)
            await _socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts.Token);
    }

    private async Task<string?> QueryAsync(string method, int id)
    {
        await SendAsync(method, id);
        var buffer = new byte[8192];
        var segment = new ArraySegment<byte>(buffer);
        if (_socket != null && _socket.State == WebSocketState.Open && _cts != null)
        {
            var result = await _socket.ReceiveAsync(segment, _cts.Token);
            return Encoding.UTF8.GetString(buffer, 0, result.Count);
        }
        return null;
    }
}

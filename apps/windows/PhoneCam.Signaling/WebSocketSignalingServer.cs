using System.Net;
using System.Net.WebSockets;
using PhoneCam.Core.Protocol;

namespace PhoneCam.Signaling;

public sealed record MessageReceivedEventArgs(SignalingConnection Connection, SignalingMessage Message);

/// <summary>
/// Local WebSocket signaling server built on <see cref="HttpListener"/> so it
/// has zero third-party dependencies. Binds only to the loopback + LAN address
/// on the chosen port. Message routing/policy lives in <see cref="SessionCoordinator"/>;
/// this class is pure transport.
/// </summary>
public sealed class WebSocketSignalingServer : IAsyncDisposable
{
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly List<SignalingConnection> _connections = new();
    private readonly object _connLock = new();
    private Task? _acceptLoop;

    public int Port { get; }
    public string Path { get; }

    public event EventHandler<SignalingConnection>? ClientConnected;
    public event EventHandler<SignalingConnection>? ClientDisconnected;
    public event EventHandler<MessageReceivedEventArgs>? MessageReceived;
    public event EventHandler<Exception>? TransportError;

    public WebSocketSignalingServer(int port = ProtocolConstants.DefaultSignalingPort, string path = "/ws", string hostBinding = "+")
    {
        Port = port;
        Path = path.StartsWith('/') ? path : "/" + path;
        // "+" binds all interfaces so LAN phones can reach the host; on Windows this
        // requires an http.sys urlacl (added by the installer) or elevation. Tests
        // pass "localhost", which needs no reservation.
        _listener.Prefixes.Add($"http://{hostBinding}:{Port}{Path}/");
    }

    public IReadOnlyList<SignalingConnection> Connections
    {
        get { lock (_connLock) return _connections.ToList(); }
    }

    public void Start()
    {
        _listener.Start();
        _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext ctx;
            try
            {
                ctx = await _listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                break; // listener stopped
            }

            if (!ctx.Request.IsWebSocketRequest)
            {
                ctx.Response.StatusCode = 426; // Upgrade Required
                ctx.Response.Close();
                continue;
            }

            _ = Task.Run(() => HandleClientAsync(ctx, ct), ct);
        }
    }

    private async Task HandleClientAsync(HttpListenerContext ctx, CancellationToken ct)
    {
        SignalingConnection? conn = null;
        try
        {
            WebSocketContext wsCtx = await ctx.AcceptWebSocketAsync(subProtocol: null).ConfigureAwait(false);
            string remoteKey = ctx.Request.RemoteEndPoint?.Address.ToString() ?? "unknown";
            conn = new SignalingConnection(wsCtx.WebSocket, remoteKey);

            lock (_connLock) _connections.Add(conn);
            ClientConnected?.Invoke(this, conn);

            while (!ct.IsCancellationRequested)
            {
                byte[]? raw = await conn.ReceiveAsync(ct).ConfigureAwait(false);
                if (raw is null) break;

                DecodeResult decoded = MessageCodec.Decode(raw);
                if (!decoded.Ok)
                {
                    // Never crash on bad input; inform the peer and continue.
                    await conn.SendAsync(SignalingMessage.Create(MessageType.Error,
                        new ErrorPayload { Code = decoded.ErrorCode!, Message = decoded.ErrorMessage! }), ct)
                        .ConfigureAwait(false);
                    continue;
                }

                MessageReceived?.Invoke(this, new MessageReceivedEventArgs(conn, decoded.Message!));
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            TransportError?.Invoke(this, ex);
        }
        finally
        {
            if (conn is not null)
            {
                lock (_connLock) _connections.Remove(conn);
                ClientDisconnected?.Invoke(this, conn);
                await conn.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    public async Task BroadcastAsync(SignalingMessage message, CancellationToken ct)
    {
        foreach (var c in Connections)
            await c.SendAsync(message, ct).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        try { _listener.Stop(); } catch (ObjectDisposedException) { }
        foreach (var c in Connections)
            await c.DisposeAsync().ConfigureAwait(false);
        if (_acceptLoop is not null)
        {
            try { await _acceptLoop.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        _listener.Close();
        _cts.Dispose();
    }
}

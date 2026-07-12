using System.Net.WebSockets;
using System.Text;
using PhoneCam.Core.Protocol;

namespace PhoneCam.Signaling;

/// <summary>
/// A single connected signaling peer. Wraps a <see cref="WebSocket"/> with safe,
/// size-bounded send/receive and a stable identity for the coordinator.
/// </summary>
public sealed class SignalingConnection : IAsyncDisposable
{
    private readonly WebSocket _socket;
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public string ConnectionId { get; } = Guid.NewGuid().ToString("N");
    public string RemoteKey { get; }
    public string? DeviceId { get; internal set; }
    public bool IsAuthorized { get; internal set; }

    internal SignalingConnection(WebSocket socket, string remoteKey)
    {
        _socket = socket;
        RemoteKey = remoteKey;
    }

    public bool IsOpen => _socket.State == WebSocketState.Open;

    public async Task SendAsync(SignalingMessage message, CancellationToken ct)
    {
        byte[] bytes = MessageCodec.Encode(message);
        await _sendLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_socket.State == WebSocketState.Open)
                await _socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct)
                    .ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    /// <summary>
    /// Reads one full logical message. Returns null on close. Enforces the max
    /// message size, aborting a peer that tries to send an oversized frame.
    /// </summary>
    internal async Task<byte[]?> ReceiveAsync(CancellationToken ct)
    {
        var buffer = new byte[8192];
        using var ms = new MemoryStream();
        while (true)
        {
            WebSocketReceiveResult result;
            try
            {
                result = await _socket.ReceiveAsync(buffer, ct).ConfigureAwait(false);
            }
            catch (WebSocketException)
            {
                return null;
            }

            if (result.MessageType == WebSocketMessageType.Close)
                return null;

            ms.Write(buffer, 0, result.Count);
            if (ms.Length > ProtocolConstants.MaxMessageBytes)
            {
                await CloseAsync(WebSocketCloseStatus.MessageTooBig, "message too big").ConfigureAwait(false);
                return null;
            }

            if (result.EndOfMessage)
                return ms.ToArray();
        }
    }

    public async Task CloseAsync(WebSocketCloseStatus status, string reason)
    {
        try
        {
            if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await _socket.CloseAsync(status, reason, CancellationToken.None).ConfigureAwait(false);
        }
        catch (WebSocketException) { /* peer already gone */ }
        catch (OperationCanceledException) { }
    }

    public async ValueTask DisposeAsync()
    {
        await CloseAsync(WebSocketCloseStatus.NormalClosure, "disposing").ConfigureAwait(false);
        _socket.Dispose();
        _sendLock.Dispose();
    }

    internal static string EncodeText(SignalingMessage m) => Encoding.UTF8.GetString(MessageCodec.Encode(m));
}

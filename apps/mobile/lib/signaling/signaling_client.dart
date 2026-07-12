import 'dart:async';
import 'package:web_socket_channel/web_socket_channel.dart';
import '../protocol/signaling_message.dart';

/// WebSocket signaling client to the Windows host. Reconnect/backoff is driven by
/// the connection state machine; this class is the transport. Malformed inbound
/// frames are dropped (logged), never fatal.
class SignalingClient {
  WebSocketChannel? _channel;
  StreamSubscription? _sub;
  int _nonce = 1;

  final _messages = StreamController<SignalingMessage>.broadcast();
  Stream<SignalingMessage> get messages => _messages.stream;

  final void Function(Object error)? onError;
  final void Function()? onClosed;

  SignalingClient({this.onError, this.onClosed});

  Future<void> connect(String host, int port, {String path = '/ws'}) async {
    await close();
    final uri = Uri.parse('ws://$host:$port$path');
    final channel = WebSocketChannel.connect(uri);
    _channel = channel;
    _sub = channel.stream.listen(
      (data) {
        try {
          _messages.add(SignalingMessage.decode(data as String));
        } catch (e) {
          onError?.call(e); // malformed frame — ignore, stay connected
        }
      },
      onError: (e) => onError?.call(e),
      onDone: () => onClosed?.call(),
      cancelOnError: false,
    );
  }

  void send(SignalingMessage message) {
    final ch = _channel;
    if (ch == null) return;
    // Attach a monotonically increasing nonce for replay protection post-pairing.
    final withNonce = SignalingMessage(
      messageType: message.messageType,
      sessionId: message.sessionId,
      deviceId: message.deviceId,
      nonce: _nonce++,
      payload: message.payload,
    );
    ch.sink.add(withNonce.encode());
  }

  Future<void> close() async {
    await _sub?.cancel();
    _sub = null;
    await _channel?.sink.close();
    _channel = null;
  }

  Future<void> dispose() async {
    await close();
    await _messages.close();
  }
}

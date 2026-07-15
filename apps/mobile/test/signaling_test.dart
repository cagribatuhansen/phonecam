import 'package:flutter_test/flutter_test.dart';
import 'package:phonecam/protocol/signaling_message.dart';

void main() {
  group('SignalingMessage serialization', () {
    test('round-trips envelope and payload', () {
      final m = SignalingMessage(
        messageType: MessageType.offer,
        deviceId: 'dev-1',
        sessionId: 'sess-1',
        nonce: 7,
        payload: {'type': 'offer', 'sdp': 'v=0'},
      );
      final d = SignalingMessage.decode(m.encode());
      expect(d.messageType, MessageType.offer);
      expect(d.deviceId, 'dev-1');
      expect(d.nonce, 7);
      expect(d.payload['sdp'], 'v=0');
    });

    test('unknown message type is parsed safely (kept as a string)', () {
      const raw =
          '{"protocolVersion":1,"messageType":"some_future_type","payload":{}}';
      final d = SignalingMessage.decode(raw);
      expect(d.messageType, 'some_future_type');
    });

    test('malformed JSON throws FormatException, not a crash', () {
      expect(
          () => SignalingMessage.decode('{ not json '), throwsFormatException);
    });

    test('empty input throws FormatException', () {
      expect(() => SignalingMessage.decode(''), throwsFormatException);
    });

    test('protocol version mismatch is rejected', () {
      const raw =
          '{"protocolVersion":999,"messageType":"heartbeat","payload":{}}';
      expect(() => SignalingMessage.decode(raw), throwsFormatException);
    });

    test('oversized message is rejected', () {
      final big = 'x' * (ProtocolConstants.maxMessageBytes + 1);
      expect(() => SignalingMessage.decode(big), throwsFormatException);
    });

    test('message type constants match the wire strings', () {
      expect(MessageType.pairRequest, 'pair_request');
      expect(MessageType.iceCandidate, 'ice_candidate');
      expect(MessageType.pairSuccess, 'pair_success');
    });
  });
}

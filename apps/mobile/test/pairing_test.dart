import 'package:flutter_test/flutter_test.dart';
import 'package:phonecam/pairing/pairing_crypto.dart';
import 'package:phonecam/protocol/signaling_message.dart';

void main() {
  test('pairing proof matches the shared cross-language vector', () {
    // Must equal shared/test-vectors/pairing-proof.json and the C# implementation.
    expect(
      PairingCrypto.computeProof('123456', 'abc'),
      '9s7W9Ig__AmBprmUWBn2gBArQwl62O96Dfm94G-z0uQ',
    );
  });

  test('signaling envelope round-trips and uses snake_case type', () {
    final msg = SignalingMessage(
      messageType: MessageType.offer,
      deviceId: 'dev-1',
      payload: {'type': 'offer', 'sdp': 'v=0'},
    );
    final decoded = SignalingMessage.decode(msg.encode());
    expect(decoded.messageType, 'offer');
    expect(decoded.payload['sdp'], 'v=0');
  });

  test('version mismatch is rejected', () {
    const raw =
        '{"protocolVersion":999,"messageType":"heartbeat","payload":{}}';
    expect(() => SignalingMessage.decode(raw), throwsFormatException);
  });
}

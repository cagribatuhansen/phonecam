import 'package:flutter_test/flutter_test.dart';
import 'package:phonecam/core/ice_configuration.dart';
import 'package:phonecam/media/media_source.dart';
import 'package:phonecam/media/simulator_test_media_source.dart';
import 'package:phonecam/signaling/signaling_client.dart';
import 'package:phonecam/webrtc/webrtc_sender.dart';

WebRtcSender _sender(IceConfiguration ice) => WebRtcSender(
      signaling: SignalingClient(),
      deviceId: 'dev-test',
      iceConfig: ice,
      mediaSource: SimulatorTestMediaSource(const VideoConfig()),
    );

void main() {
  const sampleSdp = 'v=0\r\n'
      'c=IN IP4 192.168.1.27\r\n'
      'a=candidate:1 1 udp 2130706431 192.168.1.27 51000 typ host\r\n'
      'a=candidate:2 1 udp 2130706430 10.20.30.40 51000 typ host\r\n';

  test(
      'emulator profile rewrites host-candidate IPs and c= line to signaling host',
      () {
    final s = _sender(IceConfiguration.androidEmulator('10.0.2.2'));
    final out = s.rewriteHostCandidates(sampleSdp);
    expect(out, contains('c=IN IP4 10.0.2.2'));
    expect(
        out, contains('candidate:1 1 udp 2130706431 10.0.2.2 51000 typ host'));
    expect(
        out, contains('candidate:2 1 udp 2130706430 10.0.2.2 51000 typ host'));
    expect(out, isNot(contains('192.168.1.27')));
  });

  test('physical-device profile leaves the SDP untouched (no rewrite)', () {
    final s = _sender(IceConfiguration.physicalDevice());
    final out = s.rewriteHostCandidates(sampleSdp);
    expect(out, equals(sampleSdp));
    expect(out, contains('192.168.1.27'));
  });

  test('iceServers default to empty (LAN, no TURN) and are configurable', () {
    expect(IceConfiguration.physicalDevice().iceServers, isEmpty);
    final withTurn = IceConfiguration.physicalDevice(iceServers: [
      {'urls': 'turn:example.local:3478'}
    ]);
    expect(withTurn.iceServers, hasLength(1));
  });
}

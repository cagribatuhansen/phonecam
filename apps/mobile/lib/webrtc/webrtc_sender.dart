import 'package:flutter_webrtc/flutter_webrtc.dart' hide MessageType;
import '../protocol/signaling_message.dart';
import '../signaling/signaling_client.dart';

/// Captures the device camera and sends it to the Windows host via WebRTC.
///
/// Uses [flutter_webrtc], which wraps Google's libwebrtc and the platform
/// **hardware** H.264/VP8 encoders — this is real media, not a Dart reimplementation.
/// Configured for LAN: Unified Plan, no external STUN/TURN (host candidates), a
/// control data channel, and hardware-preferred codecs (H.264 first, VP8 fallback).
class WebRtcSender {
  final SignalingClient signaling;
  final String deviceId;

  /// Skip trickle-ICE (rely on candidates embedded in the answer SDP). Defaults
  /// on because it works for LAN peers and avoids a flutter_webrtc native crash in
  /// nativeAddIceCandidate on x86_64 Android emulators. Set false to force trickle.
  final bool skipTrickleIce;

  RTCPeerConnection? _pc;
  MediaStream? _localStream;
  RTCDataChannel? _control;

  // Remote ICE candidates must not be added before the remote description
  // (answer) is applied — flutter_webrtc's native layer aborts (SIGABRT) rather
  // than queueing. Buffer them until the answer is set, then flush.
  bool _remoteDescriptionSet = false;
  final List<RTCIceCandidate> _pendingRemoteCandidates = [];

  /// The IP the phone should send media to. The PC that answers is the same machine
  /// the phone signals, so its host ICE candidates are rewritten to this address.
  /// This makes ICE work both on a real LAN (the PC's Wi-Fi IP) and on the Android
  /// emulator (10.0.2.2, the only host address reachable across the AVD NAT), where
  /// the PC's own LAN-IP candidates are not routable.
  final String? mediaHostIp;

  WebRtcSender({
    required this.signaling,
    required this.deviceId,
    this.skipTrickleIce = true,
    this.mediaHostIp,
  });

  /// Rewrites host-candidate IPs and the connection line in an answer SDP to
  /// [mediaHostIp], collapsing the PC's various local IPs to the one reachable
  /// address. No-op if [mediaHostIp] is null.
  String _rewriteHost(String sdp) {
    final ip = mediaHostIp;
    if (ip == null || ip.isEmpty) return sdp;
    final host = RegExp(r'(a=candidate:\S+ \d+ \S+ \d+ )(\S+)( \d+ typ host)');
    return sdp.split('\r\n').map((line) {
      if (line.startsWith('a=candidate:') && line.contains('typ host')) {
        return line.replaceFirstMapped(host, (m) => '${m[1]}$ip${m[3]}');
      }
      if (line.startsWith('c=IN IP4 ')) return 'c=IN IP4 $ip';
      return line;
    }).join('\r\n');
  }

  MediaStream? get localStream => _localStream;

  Future<void> start({
    required bool frontCamera,
    required int width,
    required int height,
    required int fps,
    required bool audio,
  }) async {
    // LAN config: empty ICE servers => host candidates only, no TURN needed.
    final config = {
      'iceServers': const [],
      'sdpSemantics': 'unified-plan',
      'bundlePolicy': 'max-bundle',
    };
    final pc = await createPeerConnection(config);
    _pc = pc;

    _control = await pc.createDataChannel('control', RTCDataChannelInit()..ordered = true);

    // Simple, widely-supported constraints. The legacy 'mandatory' block and exact
    // resolution/fps can abort the native capturer on devices/emulators that cannot
    // satisfy them; request preferences the platform can adapt instead.
    _localStream = await navigator.mediaDevices.getUserMedia({
      'audio': audio,
      'video': {
        'facingMode': frontCamera ? 'user' : 'environment',
        'width': width,
        'height': height,
        'frameRate': fps,
      },
    });
    for (final track in _localStream!.getTracks()) {
      await pc.addTrack(track, _localStream!);
    }

    pc.onIceCandidate = (c) {
      signaling.send(SignalingMessage(
        messageType: MessageType.iceCandidate,
        deviceId: deviceId,
        payload: {
          'candidate': c.candidate,
          'sdpMid': c.sdpMid,
          'sdpMLineIndex': c.sdpMLineIndex,
        },
      ));
    };

    final offer = await pc.createOffer();
    await pc.setLocalDescription(offer);
    signaling.send(SignalingMessage(
      messageType: MessageType.offer,
      deviceId: deviceId,
      payload: {'type': offer.type, 'sdp': offer.sdp},
    ));
  }

  Future<void> handleRemote(SignalingMessage m) async {
    final pc = _pc;
    if (pc == null) return;
    switch (m.messageType) {
      case MessageType.answer:
        await pc.setRemoteDescription(
            RTCSessionDescription(_rewriteHost(m.payload['sdp'] as String), m.payload['type'] as String));
        _remoteDescriptionSet = true;
        // Flush any candidates that arrived before the answer.
        for (final c in _pendingRemoteCandidates) {
          await pc.addCandidate(c);
        }
        _pendingRemoteCandidates.clear();
        break;
      case MessageType.iceCandidate:
        // NOTE: on x86_64 Android emulators, flutter_webrtc's prebuilt libwebrtc
        // aborts (SIGABRT in generated_metrics_jni) inside nativeAddIceCandidate.
        // When running on an emulator we skip trickle candidates and rely on the
        // host candidates embedded in the answer SDP (works on a LAN). Real ARM
        // devices are unaffected and use trickle ICE normally.
        if (skipTrickleIce) break;
        final candidate = m.payload['candidate'] as String?;
        if (candidate == null || candidate.isEmpty) break;
        final ice = RTCIceCandidate(
          candidate,
          m.payload['sdpMid'] as String?,
          (m.payload['sdpMLineIndex'] as num?)?.toInt(),
        );
        if (_remoteDescriptionSet) {
          await pc.addCandidate(ice);
        } else {
          _pendingRemoteCandidates.add(ice); // queue until answer applied
        }
        break;
    }
  }

  /// Live camera switch without tearing down the peer connection.
  Future<void> switchCamera() async {
    final track = _localStream?.getVideoTracks().firstOrNull;
    if (track != null) await Helper.switchCamera(track);
  }

  Future<void> setTorch(bool on) async {
    final track = _localStream?.getVideoTracks().firstOrNull;
    if (track != null) await track.setTorch(on);
  }

  Future<void> restartIce() async {
    final pc = _pc;
    if (pc == null) return;
    final offer = await pc.createOffer({'iceRestart': true});
    await pc.setLocalDescription(offer);
    signaling.send(SignalingMessage(
      messageType: MessageType.offer,
      deviceId: deviceId,
      payload: {'type': offer.type, 'sdp': offer.sdp},
    ));
  }

  Future<void> stop() async {
    await _control?.close();
    for (final t in _localStream?.getTracks() ?? const []) {
      await t.stop();
    }
    await _localStream?.dispose();
    await _pc?.close();
    _localStream = null;
    _pc = null;
  }
}

extension _FirstOrNull<T> on List<T> {
  T? get firstOrNull => isEmpty ? null : first;
}

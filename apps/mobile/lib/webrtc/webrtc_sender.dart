import 'package:flutter_webrtc/flutter_webrtc.dart' hide MessageType;

import '../core/ice_configuration.dart';
import '../media/media_source.dart';
import '../protocol/signaling_message.dart';
import '../signaling/signaling_client.dart';

/// Captures a [MediaSource] (real camera or simulator test pattern) and sends it
/// to the Windows host via WebRTC. Uses [flutter_webrtc] (libwebrtc + hardware
/// H.264/VP8 encoders on real devices). LAN-oriented: Unified Plan, host
/// candidates by default, a control data channel.
///
/// All platform/environment-specific ICE behaviour is supplied via
/// [IceConfiguration], so the Android-emulator workarounds never leak onto real
/// devices or iOS.
class WebRtcSender {
  final SignalingClient signaling;
  final String deviceId;
  final IceConfiguration iceConfig;
  final MediaSource mediaSource;

  RTCPeerConnection? _pc;
  RTCDataChannel? _control;

  // Remote ICE candidates must not be added before the remote description
  // (answer) is applied — flutter_webrtc's native layer can abort rather than
  // queue. Buffer them until the answer is set, then flush.
  bool _remoteDescriptionSet = false;
  final List<RTCIceCandidate> _pendingRemoteCandidates = [];

  WebRtcSender({
    required this.signaling,
    required this.deviceId,
    required this.iceConfig,
    required this.mediaSource,
  });

  MediaStream? get localStream => mediaSource.webrtcStream;

  /// Rewrites host-candidate IPs and the connection line in an answer SDP to the
  /// configured [IceConfiguration.signalingHost]. Only used when
  /// [IceConfiguration.rewriteHostCandidates] is set (Android emulator). Exposed
  /// for unit testing.
  String rewriteHostCandidates(String sdp) {
    if (!iceConfig.rewriteHostCandidates) return sdp;
    final ip = iceConfig.signalingHost;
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

  Future<void> start() async {
    final config = {
      'iceServers': iceConfig.iceServers,
      'sdpSemantics': 'unified-plan',
      'bundlePolicy': 'max-bundle',
    };
    final pc = await createPeerConnection(config);
    _pc = pc;

    _control = await pc.createDataChannel(
        'control', RTCDataChannelInit()..ordered = true);

    await mediaSource.start();
    final stream = mediaSource.webrtcStream;
    if (stream != null) {
      for (final track in stream.getTracks()) {
        await pc.addTrack(track, stream);
      }
    }
    // If the source provides no encodable track (iOS Simulator until the native
    // capturer is wired on macOS), the peer connection and signalling still run;
    // no video is transmitted yet. See docs/IOS_MAC_TODO.md.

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
        await pc.setRemoteDescription(RTCSessionDescription(
          rewriteHostCandidates(m.payload['sdp'] as String),
          m.payload['type'] as String,
        ));
        _remoteDescriptionSet = true;
        for (final c in _pendingRemoteCandidates) {
          await pc.addCandidate(c);
        }
        _pendingRemoteCandidates.clear();
        break;
      case MessageType.iceCandidate:
        // Non-trickle profiles (e.g. Android emulator) ignore trickled candidates
        // and rely on the ones embedded in the answer SDP.
        if (!iceConfig.useTrickleIce) break;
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
          _pendingRemoteCandidates.add(ice);
        }
        break;
    }
  }

  /// Live camera switch (real camera only).
  Future<void> switchCamera() async {
    final track = localStream?.getVideoTracks().firstOrNull;
    if (track != null) await Helper.switchCamera(track);
  }

  Future<void> setTorch(bool on) async {
    final track = localStream?.getVideoTracks().firstOrNull;
    if (track != null) await track.setTorch(on);
  }

  Future<void> restartIce() async {
    final pc = _pc;
    if (pc == null) return;
    _remoteDescriptionSet = false;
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
    await mediaSource.stop();
    await _pc?.close();
    _pc = null;
  }
}

extension _FirstOrNull<T> on List<T> {
  T? get firstOrNull => isEmpty ? null : first;
}

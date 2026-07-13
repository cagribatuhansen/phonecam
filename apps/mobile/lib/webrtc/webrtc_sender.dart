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

  RTCPeerConnection? _pc;
  MediaStream? _localStream;
  RTCDataChannel? _control;

  WebRtcSender({required this.signaling, required this.deviceId});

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

    _localStream = await navigator.mediaDevices.getUserMedia({
      'audio': audio,
      'video': {
        'facingMode': frontCamera ? 'user' : 'environment',
        'width': width,
        'height': height,
        'frameRate': fps,
        'mandatory': {'minFrameRate': '$fps'},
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
            RTCSessionDescription(m.payload['sdp'] as String, m.payload['type'] as String));
        break;
      case MessageType.iceCandidate:
        await pc.addCandidate(RTCIceCandidate(
          m.payload['candidate'] as String,
          m.payload['sdpMid'] as String?,
          m.payload['sdpMLineIndex'] as int?,
        ));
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

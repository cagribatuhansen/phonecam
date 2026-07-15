import 'package:flutter_webrtc/flutter_webrtc.dart' hide MessageType;

import 'media_source.dart';

/// Real device-camera source (Android and physical iOS). Wraps `getUserMedia`,
/// which uses the platform's hardware camera + encoder. Verified working on the
/// Android emulator's emulated camera; the real iPhone camera path is verified on
/// device (see docs/IOS_MAC_TODO.md).
class CameraMediaSource implements MediaSource {
  final VideoConfig config;
  MediaStream? _stream;

  CameraMediaSource(this.config);

  @override
  bool get isTestSource => false;

  @override
  String get label => 'Camera';

  @override
  MediaStream? get webrtcStream => _stream;

  @override
  Future<void> initialize() async {}

  @override
  Future<void> start() async {
    // Simple, widely-supported constraints. The legacy 'mandatory' block and exact
    // resolution/fps can abort the native capturer on devices that cannot satisfy
    // them; request preferences the platform can adapt instead.
    _stream = await navigator.mediaDevices.getUserMedia({
      'audio': config.audio,
      'video': {
        'facingMode': config.frontCamera ? 'user' : 'environment',
        'width': config.width,
        'height': config.height,
        'frameRate': config.fps,
      },
    });
  }

  @override
  Future<void> stop() async {
    for (final t in _stream?.getTracks() ?? const []) {
      await t.stop();
    }
    await _stream?.dispose();
    _stream = null;
  }

  @override
  Future<void> dispose() => stop();
}

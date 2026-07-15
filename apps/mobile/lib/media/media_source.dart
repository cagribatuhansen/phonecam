import 'package:flutter_webrtc/flutter_webrtc.dart' hide MessageType;

/// Requested video parameters, common to the real camera and the test source.
class VideoConfig {
  final int width;
  final int height;
  final int fps;
  final bool frontCamera;
  final bool audio;

  const VideoConfig({
    this.width = 1280,
    this.height = 720,
    this.fps = 30,
    this.frontCamera = false,
    this.audio = false,
  });

  VideoConfig copyWith(
          {int? width,
          int? height,
          int? fps,
          bool? frontCamera,
          bool? audio}) =>
      VideoConfig(
        width: width ?? this.width,
        height: height ?? this.height,
        fps: fps ?? this.fps,
        frontCamera: frontCamera ?? this.frontCamera,
        audio: audio ?? this.audio,
      );
}

/// A source of video (and optional audio) that can be fed into the WebRTC sender.
/// Two concrete implementations exist: the real device camera and the iOS
/// Simulator test pattern. Keeping them behind one interface means the UI and the
/// WebRTC session never depend on which platform they run on.
abstract interface class MediaSource {
  Future<void> initialize();
  Future<void> start();
  Future<void> stop();
  Future<void> dispose();

  /// The WebRTC stream to add to the peer connection, or null if this source does
  /// not (yet) provide an encodable track on the current platform. The simulator
  /// test source needs a native RTCVideoCapturer to expose a real track — that
  /// wiring is a macOS/Xcode task (see docs/IOS_MAC_TODO.md); on the prepared
  /// Windows code its stream is null and the animated frames drive the preview.
  MediaStream? get webrtcStream;

  /// Whether this source is a synthetic test pattern (true) or a real camera.
  bool get isTestSource;

  /// Human-readable label for the UI (e.g. "iOS Simulator Test Mode").
  String get label;
}

import 'dart:async';

import 'package:flutter_webrtc/flutter_webrtc.dart' hide MessageType;

import 'media_source.dart';

/// One synthetic test frame's metadata. The pixels are painted by
/// `TestPatternView` (UI) or a native capturer; this object carries the
/// animated state so both the preview and unit tests can observe it.
class TestFrame {
  final int frameNumber;
  final int width;
  final int height;
  final int fps;
  final DateTime timestamp;

  /// 0..1 animation phase, advances every frame; drives the moving shape/colour.
  final double phase;

  const TestFrame({
    required this.frameNumber,
    required this.width,
    required this.height,
    required this.fps,
    required this.timestamp,
    required this.phase,
  });
}

/// Animated test-pattern source for the iOS Simulator, which has no usable camera.
/// It never opens the camera and never asks for camera permission. It emits an
/// endlessly changing [TestFrame] stream (frame number, resolution, fps, clock,
/// moving phase) that the preview renders as "PhoneCam / iOS Simulator / WxH / FPS".
///
/// It uses the same [MediaSource] interface as the real camera, so the WebRTC
/// session and UI treat it identically. Exposing these frames as an encodable
/// WebRTC track requires a native RTCVideoCapturer producing CVPixelBuffers — that
/// binding is done on macOS/Xcode (see docs/IOS_MAC_TODO.md); until then
/// [webrtcStream] is null and the frames drive the on-screen preview only.
class SimulatorTestMediaSource implements MediaSource {
  VideoConfig config;
  final Duration Function(int fps)? _framePeriodOverride;

  final _controller = StreamController<TestFrame>.broadcast();
  Timer? _timer;
  int _frameNumber = 0;
  bool _running = false;
  final DateTime Function() _clock;

  SimulatorTestMediaSource(
    this.config, {
    DateTime Function()? clock,
    Duration Function(int fps)? framePeriod,
  })  : _clock = clock ?? DateTime.now,
        _framePeriodOverride = framePeriod;

  @override
  bool get isTestSource => true;

  @override
  String get label => 'iOS Simulator Test Mode';

  /// The synthetic source never provides a WebRTC track from pure Dart. The native
  /// test-pattern capturer (Mac task) fills this in; null here is expected.
  @override
  MediaStream? get webrtcStream => null;

  Stream<TestFrame> get frames => _controller.stream;
  int get frameCount => _frameNumber;
  bool get isRunning => _running;

  Duration get _period =>
      _framePeriodOverride?.call(config.fps) ??
      Duration(microseconds: (1000000 / config.fps).round());

  @override
  Future<void> initialize() async {}

  @override
  Future<void> start() async {
    if (_running) return;
    _running = true;
    _timer = Timer.periodic(_period, (_) => _emit());
    _emit(); // emit the first frame immediately
  }

  TestFrame _nextFrame() {
    _frameNumber++;
    return TestFrame(
      frameNumber: _frameNumber,
      width: config.width,
      height: config.height,
      fps: config.fps,
      timestamp: _clock(),
      phase: (_frameNumber % 120) / 120.0,
    );
  }

  void _emit() {
    if (!_running || _controller.isClosed) return;
    _controller.add(_nextFrame());
  }

  /// Manually advance one frame — used by tests to avoid real timers. Works
  /// regardless of [isRunning] so pure logic can be exercised without a clock.
  TestFrame tick() {
    final f = _nextFrame();
    if (!_controller.isClosed) _controller.add(f);
    return f;
  }

  @override
  Future<void> stop() async {
    _running = false;
    _timer?.cancel();
    _timer = null;
  }

  @override
  Future<void> dispose() async {
    await stop();
    await _controller.close();
  }
}

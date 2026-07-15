import 'package:flutter_test/flutter_test.dart';
import 'package:phonecam/media/media_source.dart';
import 'package:phonecam/media/simulator_test_media_source.dart';

void main() {
  group('SimulatorTestMediaSource', () {
    test('is a test source and never provides a real WebRTC stream', () {
      final s = SimulatorTestMediaSource(const VideoConfig());
      expect(s.isTestSource, isTrue);
      expect(s.webrtcStream, isNull);
      expect(s.label, contains('Simulator'));
    });

    test('frame counter increases on each tick', () {
      final s = SimulatorTestMediaSource(const VideoConfig());
      expect(s.frameCount, 0);
      final f1 = s.tick();
      final f2 = s.tick();
      expect(f1.frameNumber, 1);
      expect(f2.frameNumber, 2);
      expect(s.frameCount, 2);
    });

    test('frames carry the requested resolution and fps', () {
      final s = SimulatorTestMediaSource(
          const VideoConfig(width: 1280, height: 720, fps: 30));
      final f = s.tick();
      expect(f.width, 1280);
      expect(f.height, 720);
      expect(f.fps, 30);
    });

    test('phase advances and wraps, proving animation', () {
      final s = SimulatorTestMediaSource(const VideoConfig());
      final phases = List.generate(4, (_) => s.tick().phase);
      expect(phases.toSet().length, greaterThan(1)); // frames differ
    });

    test('frames stream emits while running and stops after dispose', () async {
      var t = DateTime(2026, 1, 1);
      final s = SimulatorTestMediaSource(
        const VideoConfig(fps: 1000),
        clock: () => t,
        framePeriod: (_) => const Duration(milliseconds: 5),
      );
      final received = <TestFrame>[];
      final sub = s.frames.listen(received.add);
      await s.start();
      await Future<void>.delayed(const Duration(milliseconds: 40));
      await s.stop();
      final countAtStop = received.length;
      expect(countAtStop, greaterThan(0),
          reason: 'frames emitted while running');
      await Future<void>.delayed(const Duration(milliseconds: 30));
      expect(received.length, countAtStop, reason: 'no frames after stop');
      await sub.cancel();
      await s.dispose();
    });

    test('does not emit before start', () async {
      final s = SimulatorTestMediaSource(const VideoConfig());
      final received = <TestFrame>[];
      final sub = s.frames.listen(received.add);
      await Future<void>.delayed(const Duration(milliseconds: 20));
      expect(received, isEmpty);
      await sub.cancel();
      await s.dispose();
    });
  });
}

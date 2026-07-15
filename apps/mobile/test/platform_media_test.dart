import 'package:flutter_test/flutter_test.dart';
import 'package:phonecam/core/ice_configuration.dart';
import 'package:phonecam/core/platform_environment.dart';
import 'package:phonecam/media/camera_media_source.dart';
import 'package:phonecam/media/media_source.dart';
import 'package:phonecam/media/media_source_factory.dart';
import 'package:phonecam/media/simulator_test_media_source.dart';

void main() {
  const factory = MediaSourceFactory();
  const cfg = VideoConfig();

  group('MediaSourceFactory selection', () {
    test('Android uses the real camera', () {
      final s =
          factory.create(const FakePlatformEnvironment(isAndroid: true), cfg);
      expect(s, isA<CameraMediaSource>());
      expect(s.isTestSource, isFalse);
    });

    test('physical iOS device uses the real camera', () {
      final s = factory.create(
        const FakePlatformEnvironment(isIOS: true, isIOSSimulator: false),
        cfg,
      );
      expect(s, isA<CameraMediaSource>());
    });

    test('iOS Simulator uses the test source', () {
      final s = factory.create(
        const FakePlatformEnvironment(isIOS: true, isIOSSimulator: true),
        cfg,
      );
      expect(s, isA<SimulatorTestMediaSource>());
      expect(s.isTestSource, isTrue);
    });
  });

  group('PlatformEnvironment', () {
    test('physical iOS device derived from isIOS && !simulator', () {
      const env = FakePlatformEnvironment(isIOS: true, isIOSSimulator: false);
      expect(env.isPhysicalIOSDevice, isTrue);
    });
    test('simulator is not a physical device', () {
      const env = FakePlatformEnvironment(isIOS: true, isIOSSimulator: true);
      expect(env.isPhysicalIOSDevice, isFalse);
    });
  });

  group('IceConfiguration.forEnvironment', () {
    test('Android + AVD loopback -> emulator profile (no trickle, rewrite)',
        () {
      final c = IceConfiguration.forEnvironment(
          const FakePlatformEnvironment(isAndroid: true), '10.0.2.2');
      expect(c.useTrickleIce, isFalse);
      expect(c.rewriteHostCandidates, isTrue);
      expect(c.signalingHost, '10.0.2.2');
    });

    test('Android on a real LAN IP -> standard trickle, no rewrite', () {
      final c = IceConfiguration.forEnvironment(
          const FakePlatformEnvironment(isAndroid: true), '192.168.1.27');
      expect(c.useTrickleIce, isTrue);
      expect(c.rewriteHostCandidates, isFalse);
    });

    test('iOS never uses the emulator workarounds', () {
      final c = IceConfiguration.forEnvironment(
          const FakePlatformEnvironment(isIOS: true), '192.168.1.27');
      expect(c.useTrickleIce, isTrue);
      expect(c.rewriteHostCandidates, isFalse);
    });

    test('iOS Simulator with a LAN IP still uses standard ICE (no rewrite)',
        () {
      final c = IceConfiguration.forEnvironment(
          const FakePlatformEnvironment(isIOS: true, isIOSSimulator: true),
          '192.168.1.50');
      expect(c.rewriteHostCandidates, isFalse);
      expect(c.useTrickleIce, isTrue);
    });
  });
}

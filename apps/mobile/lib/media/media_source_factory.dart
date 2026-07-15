import '../core/platform_environment.dart';
import 'camera_media_source.dart';
import 'media_source.dart';
import 'simulator_test_media_source.dart';

/// Chooses the right [MediaSource] for the current platform:
/// - iOS Simulator  → [SimulatorTestMediaSource] (no camera; animated test pattern)
/// - everything else (Android, physical iOS) → [CameraMediaSource] (real camera)
///
/// Injectable and pure, so tests assert the selection with a [FakePlatformEnvironment].
class MediaSourceFactory {
  const MediaSourceFactory();

  MediaSource create(PlatformEnvironment env, VideoConfig config) {
    if (env.isIOSSimulator) {
      return SimulatorTestMediaSource(config);
    }
    return CameraMediaSource(config);
  }
}

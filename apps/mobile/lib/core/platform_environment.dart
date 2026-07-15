import 'dart:io' show Platform;

/// Abstraction over the runtime platform so UI and media code never touch
/// `dart:io` / native APIs directly. This makes platform-dependent behaviour
/// (real camera vs. simulator test source, ICE tweaks) injectable and testable.
///
/// NOTE: reliable iOS-Simulator detection ultimately happens in native Swift
/// (see docs/IOS_MAC_TODO.md). The Dart heuristic below is a best effort and is
/// only exercised for real on macOS; on Windows it always reports non-iOS.
abstract interface class PlatformEnvironment {
  bool get isAndroid;
  bool get isIOS;

  /// True on the iOS Simulator (no usable camera → use the test source).
  bool get isIOSSimulator;

  /// True on a physical iPhone/iPad (use the real camera).
  bool get isPhysicalIOSDevice;
}

/// Default implementation backed by `dart:io`. iOS-Simulator detection uses the
/// `SIMULATOR_*` environment variables the simulator sets; this is verified only
/// on macOS. Prefer confirming with a native channel on device (Mac TODO).
class DefaultPlatformEnvironment implements PlatformEnvironment {
  const DefaultPlatformEnvironment();

  @override
  bool get isAndroid => Platform.isAndroid;

  @override
  bool get isIOS => Platform.isIOS;

  @override
  bool get isIOSSimulator {
    if (!Platform.isIOS) return false;
    final env = Platform.environment;
    return env.containsKey('SIMULATOR_DEVICE_NAME') ||
        env.containsKey('SIMULATOR_UDID') ||
        env.containsKey('SIMULATOR_ROOT');
  }

  @override
  bool get isPhysicalIOSDevice => Platform.isIOS && !isIOSSimulator;
}

/// Fixed environment for unit tests — lets tests exercise Android / physical-iOS
/// / iOS-Simulator branches deterministically without a real device.
class FakePlatformEnvironment implements PlatformEnvironment {
  const FakePlatformEnvironment({
    this.isAndroid = false,
    this.isIOS = false,
    this.isIOSSimulator = false,
  });

  @override
  final bool isAndroid;
  @override
  final bool isIOS;
  @override
  final bool isIOSSimulator;
  @override
  bool get isPhysicalIOSDevice => isIOS && !isIOSSimulator;
}

import '../core/platform_environment.dart';

/// Camera / microphone / local-network permission requests, behind an interface
/// so the UI does not depend on platform permission plumbing and tests can fake it.
///
/// On iOS the actual system prompts are driven by the native permission APIs and
/// the Info.plist usage strings; those are exercised on device (see
/// docs/IOS_MAC_TODO.md). The iOS "Local Network" permission in particular can only
/// be verified on a real network with the PC present.
abstract interface class PermissionService {
  Future<bool> requestCameraPermission();
  Future<bool> requestMicrophonePermission();

  /// iOS Local Network permission (NSLocalNetworkUsageDescription). No-op / true on
  /// Android. Real prompt appears on the first LAN connection attempt on iOS.
  Future<bool> requestLocalNetworkPermission();
}

/// Default implementation. The iOS Simulator test source needs no camera/mic, so
/// on the Simulator these return true without prompting. On a physical device the
/// prompts are handled by flutter_webrtc's `getUserMedia` when the camera starts;
/// this service centralizes the intent and the Simulator short-circuit.
class DefaultPermissionService implements PermissionService {
  final PlatformEnvironment env;
  const DefaultPermissionService(this.env);

  @override
  Future<bool> requestCameraPermission() async {
    if (env.isIOSSimulator) return true; // test source never opens the camera
    return true; // getUserMedia triggers the real OS prompt when media starts
  }

  @override
  Future<bool> requestMicrophonePermission() async {
    if (env.isIOSSimulator) return true;
    return true;
  }

  @override
  Future<bool> requestLocalNetworkPermission() async {
    // Android has no equivalent gate; iOS prompts on first LAN socket use.
    return true;
  }
}

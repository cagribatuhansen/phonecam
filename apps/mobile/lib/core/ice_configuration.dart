import 'platform_environment.dart';

/// Per-platform WebRTC/ICE behaviour. The Android **emulator** needs two
/// workarounds (skip trickle-ICE because flutter_webrtc's x86_64 libwebrtc aborts
/// in nativeAddIceCandidate, and rewrite the PC's host candidates to the reachable
/// signalling IP because the AVD NAT drops the PC's LAN candidates). Those hacks
/// must NOT leak onto real devices or iOS, so they live in a config object.
class IceConfiguration {
  /// Use trickle-ICE (add remote candidates as they arrive). Real devices: true.
  final bool useTrickleIce;

  /// Rewrite the PC's host-candidate IPs in the answer SDP to [signalingHost].
  /// Only needed on the Android emulator; false on real LAN devices/iOS.
  final bool rewriteHostCandidates;

  /// The host the phone signals to; media is sent to the same machine. Used only
  /// when [rewriteHostCandidates] is true.
  final String? signalingHost;

  /// STUN/TURN servers. Empty on a LAN (host candidates suffice). Never hard-code
  /// TURN credentials — supply them from user settings/env (see docs/SECURITY.md).
  final List<Map<String, dynamic>> iceServers;

  const IceConfiguration({
    required this.useTrickleIce,
    required this.rewriteHostCandidates,
    this.signalingHost,
    this.iceServers = const [],
  });

  /// Real iPhone/iPad on the same Wi-Fi as the PC: standard trickle-ICE, connect
  /// straight to the PC's LAN IP that the user entered — no rewrites, no emulator
  /// hacks. This is the correct iOS default.
  factory IceConfiguration.physicalDevice(
          {List<Map<String, dynamic>> iceServers = const []}) =>
      IceConfiguration(
        useTrickleIce: true,
        rewriteHostCandidates: false,
        iceServers: iceServers,
      );

  /// Android emulator: apply both workarounds, routing media to [signalingHost]
  /// (10.0.2.2, the only host address reachable across the AVD NAT).
  factory IceConfiguration.androidEmulator(String signalingHost) =>
      IceConfiguration(
        useTrickleIce: false,
        rewriteHostCandidates: true,
        signalingHost: signalingHost,
      );

  /// Picks a sane default from the platform and the host the user is connecting to.
  /// The emulator profile is chosen only for Android when the host looks like the
  /// AVD loopback alias; everything else (real Android phone, iOS device, iOS
  /// Simulator) uses the standard LAN profile.
  factory IceConfiguration.forEnvironment(
    PlatformEnvironment env,
    String host, {
    List<Map<String, dynamic>> iceServers = const [],
  }) {
    final isAvdLoopback = host.trim() == '10.0.2.2';
    if (env.isAndroid && isAvdLoopback) {
      return IceConfiguration.androidEmulator(host.trim());
    }
    return IceConfiguration.physicalDevice(iceServers: iceServers);
  }
}

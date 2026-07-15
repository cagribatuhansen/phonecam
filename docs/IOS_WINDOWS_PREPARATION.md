# iOS Client — Windows Preparation (Analysis)

This is the **Windows preparation phase** for the PhoneCam iOS client. Nothing here
was built, signed, or run in Xcode / the iOS Simulator — those steps happen on macOS
(see `MAC_IOS_HANDOFF.md`). Everything below is what was analyzed and prepared on
Windows, and what was actually verified here (`flutter analyze`, `flutter test`,
Android regression build).

## Environment (Windows)

- OS: Windows 11
- Flutter: 3.44.6 (stable), Dart 3.12.2
- Branch: `master`
- flutter_webrtc: `^0.14.1` (resolved 0.14.2)
- Android toolchain present (JDK 21 via Android Studio JBR, Android SDK 35/36)
- **macOS / Xcode / CocoaPods / iOS Simulator: not available** (by design)

## Architecture found (before this phase)

The mobile app (`apps/mobile`) is Flutter, sharing a Dart codebase with a Windows
.NET backend (signaling, WebRTC receiver, virtual camera, WPF UI). Prior mobile code:

| Concern | File | Notes |
|---------|------|-------|
| Signaling protocol/model | `lib/protocol/signaling_message.dart` | envelope + message types, mirrors `shared/schemas` |
| Pairing proof (HMAC) | `lib/pairing/pairing_crypto.dart` | matches the Windows host + shared test vector |
| WebSocket signaling | `lib/signaling/signaling_client.dart` | transport |
| Discovery | `lib/discovery/udp_discovery.dart` | UDP broadcast |
| WebRTC sender | `lib/webrtc/webrtc_sender.dart` | **had Android-emulator hacks baked in** |
| UI | `lib/main.dart` | discover → PIN → pair → stream |

### Problem: Android-emulator hacks were hardcoded

`webrtc_sender.dart` had `skipTrickleIce = true` and unconditional host-candidate IP
rewriting — needed only for the Android **x86_64 emulator** (flutter_webrtc aborts in
`nativeAddIceCandidate`; the AVD NAT drops the PC's LAN candidates). If copied to iOS
as-is these would break a real iPhone on a LAN. They had to move behind a config.

## What was prepared on Windows (this phase)

Shared, platform-neutral layers were added under `lib/`:

| Layer | File(s) | Purpose |
|-------|---------|---------|
| Platform detection | `core/platform_environment.dart` | `PlatformEnvironment` (Android / iOS / iOS-Simulator / physical-iOS), `FakePlatformEnvironment` for tests |
| ICE behaviour | `core/ice_configuration.dart` | `IceConfiguration` (trickle on/off, host-candidate rewrite, servers) with `physicalDevice` / `androidEmulator` / `forEnvironment` profiles |
| Connection phases | `core/connection_phase.dart` | `ConnectionPhase` enum (Idle … Streaming … Error) + labels |
| Media source | `media/media_source.dart` | `MediaSource` interface + `VideoConfig` |
| Real camera | `media/camera_media_source.dart` | `getUserMedia` (Android + physical iOS) |
| Simulator test source | `media/simulator_test_media_source.dart` | animated test frames (frame #, WxH, fps, clock, phase) |
| Source selection | `media/media_source_factory.dart` | iOS-Simulator → test source; else → camera |
| Permissions | `permissions/permission_service.dart` | camera / mic / local-network behind an interface |
| Test-pattern UI | `ui/test_pattern_view.dart` | renders the animated test frames |

`webrtc_sender.dart` was refactored to take a `MediaSource` + `IceConfiguration`, so the
emulator hacks are now **config-driven** and never applied to iOS or real devices.
`main.dart` chooses the source/config via `PlatformEnvironment` +
`IceConfiguration.forEnvironment`, keeping the existing Android behaviour.

## iOS native files prepared (compiled/verified only on Mac)

- `ios/Runner/Info.plist` — rebuilt from the Flutter 3.44 template (was a minimal file
  missing `UIApplicationSceneManifest` etc. that would break the build) + **Turkish**
  `NSCameraUsageDescription` / `NSMicrophoneUsageDescription` /
  `NSLocalNetworkUsageDescription` + `NSBonjourServices` (`_phonecam._tcp`).
- `ios/Runner/AppDelegate.swift`, `SceneDelegate.swift` — Flutter 3.44 defaults (verified
  byte-identical to a freshly generated template).
- `ios/Runner/CameraChannel.swift` — native channel for thermal/battery + capture
  interruptions; added missing `import UIKit`. **Not yet wired** into the engine
  (Mac TODO — new SceneDelegate lifecycle).
- Deployment target: **iOS 13.0** (Flutter default). Final value confirmed by
  `pod install` / Xcode on Mac.

## Verified on Windows

- `dart format` — clean
- `flutter analyze` — 0 errors/warnings (2 pre-existing `info` deprecations in `main.dart`)
- `flutter test` — **28 tests pass** (pairing proof, signaling (de)serialization,
  platform/media selection, ICE config profiles, simulator frame counter/resolution/
  fps/dispose, SDP host-candidate rewrite)
- `flutter build apk --debug` — **Android APK still builds** (no regression)

## NOT verified on Windows (Mac phase)

Xcode build, iOS Simulator run, CocoaPods/SwiftPM resolution, iOS native plugin
compilation, real iPhone camera, Local Network permission prompt, signing, archive.
See `IOS_MAC_TODO.md`.

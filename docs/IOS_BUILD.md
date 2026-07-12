# iOS Build

> **iOS apps cannot be built, signed, or installed on Windows.** This requires
> **macOS + Xcode**. This repo ships the complete iOS source and the exact Mac steps;
> it does **not** claim an iOS build succeeded on Windows.

## Prerequisites (macOS)

- macOS with **Xcode 15+** and command line tools
- CocoaPods (`sudo gem install cocoapods`)
- Flutter SDK
- An Apple ID (free) for a **7-day development signing** on a physical device, or a
  paid Apple Developer account for TestFlight/App Store and stable provisioning

## Build & run on Mac

```bash
cd apps/mobile
flutter pub get
cd ios && pod install && cd ..
# Simulator (no signing needed):
flutter run -d "iPhone 15"
# Physical device (needs a signing team):
open ios/Runner.xcworkspace     # set Signing team once in Xcode, then:
flutter run -d <your-iphone>
```

## Info.plist (already declared in the shipped project)

- `NSCameraUsageDescription`, `NSMicrophoneUsageDescription` — capture permissions.
- `NSLocalNetworkUsageDescription` — **required** for LAN discovery/connection on
  iOS 14+.
- `NSBonjourServices` — `_phonecam._tcp` so mDNS/Bonjour discovery is permitted.

## AVFoundation lifecycle (implemented in the Swift channel)

- `AVCaptureSession` configured and mutated only on a dedicated session queue.
- App lifecycle transitions safely stop/start the session; capture **interruptions**
  (phone call, another app taking the camera, Control Center) are observed via
  `AVCaptureSessionWasInterrupted` / `...InterruptionEnded` and surfaced in the UI.
- Thermal state (`ProcessInfo.thermalState`) drives quality reduction when the iPhone
  heats up.
- Screen kept awake during streaming (`UIApplication.isIdleTimerDisabled`).

## Honest iOS constraints (not hidden)

- iOS does **not** allow continuous camera capture while the app is backgrounded or
  the screen is locked. PhoneCam streams only while it is **foreground and active**;
  the UI states this. There is no "stream with screen locked" feature and none is
  faked.

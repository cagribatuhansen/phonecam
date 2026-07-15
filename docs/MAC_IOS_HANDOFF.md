# macOS / Xcode 26.3 — iOS Handoff Guide

This guide is for the person continuing the PhoneCam **iOS** client on a Mac with
**Xcode 26.3**. The Windows phase prepared all shared Dart code, the simulator test
source, platform abstractions, and the iOS native files. **No iOS build, Simulator
run, or Xcode step was performed on Windows** — everything in the "Verify on Mac"
sections below is still to be done.

---

## 1. Current project state

- Flutter app (`apps/mobile`) shared by Android + iOS. Android builds and runs.
- Windows .NET backend (signaling + WebRTC receiver + virtual camera + WPF UI) works.
- iOS shares the same Dart code; iOS-specific behaviour is behind interfaces
  (`MediaSource`, `PermissionService`, `PlatformEnvironment`, `IceConfiguration`).
- iOS Simulator uses `SimulatorTestMediaSource` (animated test pattern) instead of a
  camera. Wiring that pattern into a real WebRTC track needs a native capturer (below).

## 2. Completed on Windows

Shared architecture, simulator test source + preview, platform/ICE abstractions,
refactored WebRTC sender, iOS `Info.plist` (Turkish permissions + Bonjour),
Turkish permission strings, `CameraChannel.swift` (`import UIKit` fixed), Dart tests.

## 3. Verified on Windows

`dart format`, `flutter analyze` (0 errors), `flutter test` (28 pass),
`flutter build apk --debug` (Android regression OK).

## 4. NOT verifiable on Windows (do on Mac)

Xcode build, iOS Simulator, CocoaPods resolution, iOS native plugin compilation,
real iPhone camera, Local Network permission, signing, archive.

## 5. Branch & commit to use

- Branch: `master` (or the branch you were handed)
- Take the latest commit on that branch (the one that adds the iOS preparation).
- Working tree should be clean (`git status`).

## 6. Required tools (Mac)

- macOS with **Xcode 26.3** + Command Line Tools (`xcode-select --install`)
- **Flutter** (same 3.44.x as Windows, `flutter --version`)
- **CocoaPods** (`sudo gem install cocoapods` or `brew install cocoapods`) — flutter_webrtc
  ships iOS pods, so CocoaPods is required (there is no Podfile in the repo yet; Flutter
  generates it on first `pod install` / build).
- An **iOS 26 Simulator runtime** (install via Xcode ▸ Settings ▸ Components).

## 7–17. First-run commands (Mac)

```bash
git clone <REPOSITORY_URL>
cd Phonecam/apps/mobile
git checkout master

flutter --version
flutter doctor -v          # expect: Xcode ✓, CocoaPods ✓
flutter clean
flutter pub get

# iOS pods (flutter generates ios/Podfile on first build; if not, run:)
cd ios
pod install                # resolves flutter_webrtc + plugin pods
cd ..

open ios/Runner.xcworkspace   # ALWAYS the workspace, not the .xcodeproj
```

> **Swift Package Manager note:** Flutter iOS still uses **CocoaPods** by default in
> 3.44. If you have opted the project into Flutter's SwiftPM support, run
> `flutter config --enable-swift-package-manager` and `flutter pub get` instead of
> `pod install`; otherwise ignore SwiftPM. Do not force one over the other blindly.

## 18–20. Signing / bundle id / Info.plist

In Xcode (Runner target ▸ Signing & Capabilities):

- Set your **Team** and a unique **Bundle Identifier** (default `local.phonecam` from
  `--org local`; change to your own reverse-DNS id).
- Enable **Automatically manage signing** for a first device run.
- Confirm `Info.plist` shows the three usage strings (Turkish) and
  `NSBonjourServices = _phonecam._tcp`. These are already in the repo.

## 21. Deployment target

Repo default is **iOS 13.0**. If `pod install` or a plugin demands higher, raise
`IPHONEOS_DEPLOYMENT_TARGET` in Xcode (Runner + Pods) and in `ios/Podfile`
(`platform :ios, 'X.0'`) to the value CocoaPods reports, then `pod install` again.
Do **not** set it to iOS 26 arbitrarily.

## 22. Simulator Test Mode verification

```bash
open -a Simulator
xcrun simctl list devices available     # find an iOS 26 iPhone UDID
flutter devices
flutter run -d <SIMULATOR_UDID>
```

Expected on the Simulator: the app shows **"iOS Simulator Test Mode"**, an animated
test pattern (PhoneCam / iOS Simulator / resolution / fps / frame # / clock / moving
shape), and **no camera permission prompt**. Confirm the frame number keeps rising.

> **Native capturer (Simulator → WebRTC track):** the Dart `SimulatorTestMediaSource`
> drives the on-screen preview but does **not** expose an encodable WebRTC track from
> pure Dart. To actually stream the test pattern to the PC from the Simulator, add a
> native `RTCVideoCapturer` (Swift) that pushes `CVPixelBuffer`s built from the same
> test frames, and set `SimulatorTestMediaSource.webrtcStream`. This is a genuinely
> Mac/Xcode task — see `IOS_MAC_TODO.md`. Until then, Simulator media streaming to the
> PC is not expected to send video (pairing/signaling still work).

## 23. Physical iPhone camera verification

Run on a real device (`flutter run -d <iphone>`), grant the camera/mic prompts. The
real camera path (`CameraMediaSource` via `getUserMedia`) should capture and stream.

## 24–29. Connect to the Windows Host over LAN

On the Windows PC (same Wi-Fi): run `PhoneCam.Desktop` (or `PhoneCam.Host --binding +`),
note its **LAN IP** and PIN. On iOS:

1. Enter the PC's **LAN IP** (NOT 127.0.0.1 / localhost / 10.0.2.2) + port 43100 + PIN.
2. Tap Pair & Stream.
3. Verify: WebSocket connects → pairing → offer/answer → **ICE connected** → the PC's
   preview / virtual camera shows the iPhone video.
4. Ensure the Windows firewall allows the host on the Private network (see the
   `setup-windows.ps1` script / `docs/TROUBLESHOOTING.md`).

iOS uses **standard trickle-ICE straight to the LAN IP** — none of the Android-emulator
workarounds apply (`IceConfiguration.physicalDevice`).

## 30–34. Feature checks (device)

Microphone toggle, front/back camera switch, reconnection after a Wi-Fi blip,
foreground/background transitions (iOS does **not** allow camera capture while
backgrounded/locked — this is expected, not a bug), and a ~30-minute stability run.

## 35. Release build / archive

```bash
flutter build ios --debug --simulator     # Simulator (no signing)
flutter build ios --release                # device (needs signing)
# then Xcode ▸ Product ▸ Archive for distribution
```

---

### Local Network permission (important)

On iOS, the first LAN connection triggers the **Local Network** permission dialog
(from `NSLocalNetworkUsageDescription`). If denied, discovery/connection fails
silently — re-enable in Settings ▸ Privacy ▸ Local Network. This can only be tested on
a real network with the PC present.

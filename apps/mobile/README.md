# PhoneCam mobile (Flutter)

Shared Android + iOS client. Media uses `flutter_webrtc` (real libwebrtc + hardware
H.264/VP8 encoders); native platform channels cover thermal/battery and iOS capture
interruptions.

## Layout

```
lib/
  protocol/signaling_message.dart   # envelope + message types (mirror of PhoneCam.Core)
  pairing/pairing_crypto.dart       # HMAC-SHA256 proof (matches shared/test-vectors)
  discovery/udp_discovery.dart      # UDP broadcast host discovery
  signaling/signaling_client.dart   # WebSocket signaling transport
  webrtc/webrtc_sender.dart         # camera capture + WebRTC peer connection
  main.dart                         # discover -> pair -> stream UI
android/app/src/main/AndroidManifest.xml         # permissions + camera/mic FGS
android/app/src/main/kotlin/local/phonecam/CameraChannel.kt
ios/Runner/Info.plist               # camera/mic/local-network + Bonjour
ios/Runner/CameraChannel.swift      # thermal/battery + capture interruptions
test/pairing_test.dart              # cross-language conformance
```

## Build

- **Android:** `..\..\scripts\build-android.ps1` (needs Flutter + Android SDK + JDK 17).
- **iOS:** requires **macOS + Xcode** — see [../../docs/IOS_BUILD.md](../../docs/IOS_BUILD.md).
  Cannot be built on Windows.

> This project's `android/` and `ios/` runner folders are trimmed to the files that
> carry real configuration (manifest, plist, native channels). Run
> `flutter create . --platforms=android,ios` in this directory once to generate the
> Gradle/Xcode wrappers, which are environment-specific and intentionally not vendored.

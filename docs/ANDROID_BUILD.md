# Android Build

The mobile app is **Flutter** (shared with iOS) with **platform channels** dropping
to Kotlin/CameraX where the plugin is insufficient. Media uses `flutter_webrtc`
(BSD-3), which wraps Google's libwebrtc and the device **hardware** H.264/VP8 encoder.

> **Status: BUILT & VERIFIED.** `flutter build apk --debug` produces
> `build/app/outputs/flutter-apk/app-debug.apk` — verified via `aapt dump badging`:
> package `local.phonecam`, minSdk 24, targetSdk 34, compileSdk 36, permissions
> CAMERA + RECORD_AUDIO + FOREGROUND_SERVICE_CAMERA + INTERNET.

## Verified toolchain / versions

- Flutter **3.44.6** (stable), Dart 3.12 — cloned to `C:\src\flutter` and put on PATH.
- JDK: Android Studio's bundled **JBR 21** (`flutter config --jdk-dir "...\Android Studio\jbr"`).
- Android SDK: platforms 35/36, build-tools, platform-tools (`flutter config --android-sdk ...`).
- `flutter_webrtc` pinned to **^0.14.1** (0.11.x referenced the removed v1
  `PluginRegistry.Registrar` and fails on Flutter 3.29+).
- `compileSdk = 36`, `minSdk = 24`, `targetSdk = 34` in `android/app/build.gradle.kts`.
- `android/build.gradle.kts` forces all library subprojects to `compileSdk 36`
  (flutter_webrtc pins an older compileSdk that an androidx dep rejects).
- `qr_code_scanner` removed (abandoned, breaks on AGP 8); add `mobile_scanner` when
  wiring the QR flow. PIN pairing works today.

## Prerequisites (not present in this repo's build environment)

- Flutter SDK (stable) — `flutter --version`
- **JDK 17** (the machine used to author this repo has only JDK 8, which is too old)
- Android SDK + platform-tools, an emulator or a physical device
- `minSdkVersion 24` (Android 7.0) — chosen because CameraX + WebRTC HW encoding are
  reliable there, and it covers the vast majority of active devices. `targetSdk 34`.

## Build

```powershell
.\scripts\build-android.ps1            # debug APK (add -Release for release)
# or:
cd apps\mobile
flutter pub get
flutter build apk --debug
# output: apps\mobile\build\app\outputs\flutter-apk\app-debug.apk
```

## Lifecycle & permissions (implemented in the Android channel)

- **Camera/microphone** runtime permissions; if denied, the app does not crash and
  deep-links to app settings.
- **Foreground service** with a persistent notification while streaming; declared
  service types `camera` + `microphone` (required on Android 14+).
- **Wake lock / Wi-Fi lock** only while streaming; released on stop.
- Streaming continues in the background only via the foreground service, subject to
  Android's camera/mic FGS restrictions; if battery optimization kills it, the user
  is shown a clear explanation and a link to exclude the app.
- Camera is **released deterministically** on stop and on app termination.

## Native channel surface (Kotlin)

`torch`, `focus (tap-to-focus)`, `exposure`, `zoom`, `camera switch`,
`thermal status` (`PowerManager.getCurrentThermalStatus`), `battery level`, and
foreground-service start/stop. Everything else (signaling, discovery, pairing, state,
UI) is shared Dart mirroring `PhoneCam.Core` and `shared/schemas`.

# Android Build

The mobile app is **Flutter** (shared with iOS) with **platform channels** dropping
to Kotlin/CameraX where the plugin is insufficient. Media uses `flutter_webrtc`
(BSD-3), which wraps Google's libwebrtc and the device **hardware** H.264/VP8 encoder.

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

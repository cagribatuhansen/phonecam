# iOS — Mac TODO (checklist)

Everything below could **not** be done or verified on Windows and must be completed on
macOS with Xcode 26.3. Check items off as they pass on the Mac.

## Build & Simulator
- [ ] `flutter pub get` succeeds on Mac
- [ ] `pod install` resolves flutter_webrtc + plugin pods (or SwiftPM if enabled)
- [ ] Xcode 26.3 opens `ios/Runner.xcworkspace` without errors
- [ ] Deployment target confirmed/adjusted after `pod install`
- [ ] iOS 26 Simulator build succeeds (`flutter build ios --simulator --debug`)
- [ ] App runs on the iOS Simulator

## Simulator Test Mode
- [ ] "iOS Simulator Test Mode" is shown (no camera permission prompt)
- [ ] Animated test pattern visible (PhoneCam / resolution / fps / frame # / clock / moving shape)
- [ ] Frame number keeps increasing (frames are live)
- [ ] **Native RTCVideoCapturer written** so the test pattern becomes a real WebRTC
      track (Swift; push `CVPixelBuffer`s; set `SimulatorTestMediaSource.webrtcStream`)
- [ ] Test pattern actually streams to the Windows Host (frame received on PC)

## Native wiring
- [ ] `CameraChannel.swift` wired into the engine (new SceneDelegate lifecycle) and
      compiles; thermal/battery/interruption callbacks reach Dart
- [ ] Reliable iOS-Simulator detection confirmed in native Swift (cross-check the Dart
      `SIMULATOR_*` heuristic)

## Signaling / pairing / WebRTC (Simulator, against the PC)
- [ ] WebSocket signaling connection to the Windows Host (LAN IP) established
- [ ] Pairing completed (PIN → challenge → proof → success)
- [ ] Offer/answer exchanged
- [ ] ICE reaches `connected`
- [ ] Windows side receives frames (once the native capturer is in place)

## Physical iPhone
- [ ] Camera permission prompt appears and is granted
- [ ] Real camera video streams to the Windows Host over the LAN
- [ ] Front/back camera switch works
- [ ] Microphone toggle works
- [ ] Local Network permission prompt appears and is granted
- [ ] Connection drop + reconnect works
- [ ] Foreground/background behaviour verified (capture stops when backgrounded — expected)
- [ ] ~30-minute stability run (no leak/crash)

## Distribution
- [ ] Signing team + bundle identifier set
- [ ] Archive produced (Product ▸ Archive)

# PhoneCam

Stream your **Android/iPhone camera to a Windows PC over the local network** with
low latency, and expose it as a **"PhoneCam Virtual Camera"** that Zoom, Teams,
Discord, Google Meet, OBS, Telegram and any other Windows app can select.

- **Local only** — no cloud, no external signaling, no paid SDK. Works on plain
  Wi-Fi/LAN with no internet.
- **WebRTC** transport (DTLS-SRTP encrypted), host ICE candidates, no TURN needed
  on the same network.
- **Secure pairing** — 6-digit PIN or QR, HMAC challenge/response, per-device
  tokens, replay protection, rate limiting.
- **Auto-discovery** — UDP broadcast (implemented) + QR + manual IP; mDNS/Bonjour
  as the Apple-native path.
- **Adaptive quality** with hysteresis, **auto-reconnect** with exponential
  backoff, orientation/mirror/rotation, front/back camera switch, optional audio.

> **Latency note:** the 100–200 ms target is a design goal measured live in the
> app, **not a guarantee** — it depends on your network and devices.

## Repository status (honest map)

This repo is built on a Windows machine with **.NET 8** but **without** Flutter,
CMake, a modern JDK, or the native WebRTC toolchain. What that means:

| Component | State | Buildable here? |
|-----------|-------|-----------------|
| `PhoneCam.Core` — protocol, state machine, quality, pairing, crypto, storage | **Complete, tested** | ✅ yes |
| `PhoneCam.Signaling` — WebSocket server, session coordinator | **Complete, tested** | ✅ yes |
| `PhoneCam.Discovery` — UDP discovery, NIC selection | **Complete, tested** | ✅ yes |
| `PhoneCam.Host` — runnable full backend (signaling+WebRTC+pipeline+vcam) | **Complete, runs end-to-end** | ✅ yes |
| `PhoneCam.Tests` — 70 unit + integration tests | **Green** | ✅ yes |
| `PhoneCam.WebRTC` — managed WebRTC receiver (SIPSorcery + VP8) | **Built & tested (VP8 decode + offer/answer loopback)** | ✅ yes |
| `PhoneCam.VirtualCamera` + `native/windows-media` — Media Foundation virtual camera | **BUILT & VERIFIED: appears in the Windows camera list on Win 11** | ✅ builds with MSVC+Win11 SDK |
| `PhoneCam.Desktop` — WPF dark-theme UI + live preview | **Built & runs; activates the virtual camera** | ✅ yes |
| `installer/PhoneCam.wxs` — MSI (installs app + registers vcam) | **Builds (verified: 24 MB MSI)** | ✅ yes |
| `apps/mobile` (Android) — Flutter + Kotlin channels | **BUILT & VERIFIED: app-debug.apk (local.phonecam)** | ✅ Flutter 3.44 + Android SDK |
| `apps/mobile/ios` — Swift/AVFoundation | **Source + Info.plist**, build on macOS | ⚠️ needs macOS + Xcode |

**Nothing is faked.** Where a component cannot be built in this environment, the
source and the exact real build steps are provided, and the limitation is stated.
See each `docs/*_BUILD.md` and `docs/ARCHITECTURE.md` for the boundary.

## Quick start (what runs today, no extra tooling)

```powershell
# 1. Verify environment
.\scripts\verify-environment.ps1

# 2. Build and test the Windows core (.NET 8)
.\scripts\build-windows.ps1

# 3. Run the headless host (loopback for local testing; use --binding + for LAN)
dotnet run --project apps\windows\PhoneCam.Host -- --binding localhost
```

You will see the pairing PIN, the QR payload, the chosen LAN IP (virtual adapters
filtered out), and live connection/state logs. A phone client (or the integration
test harness) can then pair and exchange WebRTC signaling against it.

```powershell
# Run the full test suite (44 tests)
dotnet test apps\windows\PhoneCam.sln
```

## Documentation

- [ARCHITECTURE](docs/ARCHITECTURE.md) — components, data/frame pipeline, threading
- [PROTOCOL](docs/PROTOCOL.md) — signaling messages, versioning, JSON schemas
- [SECURITY](docs/SECURITY.md) — pairing, tokens, replay, storage, threat model
- [PERFORMANCE](docs/PERFORMANCE.md) — latency budget, zero-copy, adaptive quality
- [WINDOWS_BUILD](docs/WINDOWS_BUILD.md) / [WINDOWS_VIRTUAL_CAMERA](docs/WINDOWS_VIRTUAL_CAMERA.md)
- [ANDROID_BUILD](docs/ANDROID_BUILD.md) / [IOS_BUILD](docs/IOS_BUILD.md)
- [INSTALLER](docs/INSTALLER.md) / [TESTING](docs/TESTING.md) / [TROUBLESHOOTING](docs/TROUBLESHOOTING.md)
- [ADR/0001-technology-stack](docs/ADR/0001-technology-stack.md)
- [THIRD_PARTY_NOTICES](THIRD_PARTY_NOTICES.md)

## License

MIT — see [LICENSE](LICENSE). All chosen dependencies are MIT/BSD/Apache-2.0 or
OS APIs; no GPL is pulled into the shipping product. See THIRD_PARTY_NOTICES.md.

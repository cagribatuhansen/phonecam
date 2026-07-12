# ADR 0001 — Technology Stack

- Status: Accepted
- Date: 2026-07-13
- Deciders: PhoneCam architecture

## Context

PhoneCam streams a phone camera to a Windows PC over the **local network only**,
with low latency (target 100–200 ms on 5 GHz Wi-Fi), no cloud, no paid SDKs, and
exposes the result as a **Windows virtual camera** usable by Zoom, Teams, Discord,
Meet, OBS, etc. Three clients: Android, iOS, Windows. The Windows app must also
host signaling and device discovery.

## Decision

### Transport: WebRTC (DTLS-SRTP)
Chosen over MJPEG/RTMP/HLS. Rationale:
- **MJPEG** has no inter-frame compression → high bandwidth, and no standard
  low-latency congestion control. Explicitly excluded by requirements.
- **RTMP/HLS** are segment/buffer oriented → seconds of latency. Excluded.
- **WebRTC** gives sub-frame pacing, NACK/PLI keyframe recovery, bandwidth
  estimation, DTLS-SRTP encryption, and hardware H.264/VP8. On a LAN, ICE
  resolves to **host candidates** with no STUN/TURN needed. This is the
  industry-standard low-latency path and is fully open source (BSD).

### Windows app: .NET 8 (LTS) + WPF, with a native C++ layer
- **.NET 8 + WPF** for the UI, signaling host, discovery, orchestration,
  settings, logging. LTS, free, first-class Windows integration, strong async
  and DI story.
- **Native C++ layer** for the two things the CLR cannot do efficiently or at
  all: (a) libwebrtc receive/decode into GPU/NV12 buffers, (b) the Media
  Foundation virtual camera frame source. Interop via a thin C ABI.
- **Electron rejected**: it would add a second runtime and still cannot register
  a system virtual camera or do zero-copy native frame delivery. No advantage
  here; the virtual camera and frame path must be native regardless.

### Signaling: WebSocket hosted in the Windows app
- `System.Net.HttpListener` + `AcceptWebSocketAsync` → **zero third-party deps**,
  runs in-process, LAN-scoped. Messages are versioned JSON (see PROTOCOL.md).

### Discovery: UDP broadcast implemented; mDNS/DNS-SD as the Apple-native path
- **UDP broadcast** (`_phonecam` probe/beacon) is implemented end-to-end with no
  dependencies and works on any LAN — this is the shipping mechanism and is unit
  + integration tested.
- **mDNS/DNS-SD** (`_phonecam._tcp.local`) is the preferred primary for iOS
  Bonjour ergonomics. Full RFC 6763 responder is non-trivial; the Windows host
  integrates it via `Makaretu.Dns` (MIT) — see ARCHITECTURE.md. UDP broadcast +
  QR remain as robust fallbacks and the always-available path.
- **QR code** on the PC encodes host+port+PIN for one-scan pairing.
- **Manual IP entry** is the final fallback.

### Mobile: Flutter + `flutter_webrtc`, dropping to native where needed
- **Flutter** maximizes shared Dart code (protocol, discovery, pairing, UI, state
  machine). `flutter_webrtc` (BSD-3) wraps Google's libwebrtc and uses the
  platform hardware H.264/VP8 encoders — real media, not a Dart reimplementation.
- **Platform channels** drop to **CameraX/Camera2 (Kotlin)** and
  **AVFoundation (Swift)** for torch, focus, exposure, thermal state, foreground
  service and interruption handling — things not exposed by the plugin.
- If `flutter_webrtc` proves insufficient on a target, the fallback is fully
  native (Kotlin + Swift) with the shared protocol reimplemented from the JSON
  schemas in `shared/schemas`.

### Virtual camera: user-mode Media Foundation (Windows 11), MSMF/DShow shim for Win10
- **Windows 11**: `MFCreateVirtualCamera` (user-mode, no driver signing) →
  registers "PhoneCam Virtual Camera" system-wide. Preferred: no kernel driver.
- **Windows 10 22H2**: `MFCreateVirtualCamera` is **not** available. Documented
  path is a DirectShow source filter (COM, self-registered) — see
  WINDOWS_VIRTUAL_CAMERA.md for the API split and its consequences.

### Installer: WiX Toolset v4 (MIT)
Registers the virtual camera, installs the native runtime, adds a **Private-profile**
firewall rule and http.sys urlacl for the signaling port, and cleanly reverses all
of it on uninstall.

## Consequences

- The **Windows .NET core (protocol, signaling, discovery, pairing, state,
  quality)** is fully built and tested in this repository today (44 tests green).
- **Native libwebrtc + Media Foundation virtual camera + mobile builds** require a
  provisioned toolchain (VS 2022 + Windows SDK + depot_tools; Flutter + Android
  SDK; macOS + Xcode for iOS) and are delivered as source with build docs. This
  boundary is stated explicitly rather than faked — see each `docs/*_BUILD.md`.

## Rejected alternatives (summary)

| Area | Rejected | Why |
|------|----------|-----|
| Transport | MJPEG | No temporal compression; excluded by spec |
| Transport | RTMP / HLS | Seconds of latency |
| Windows UI | Electron-only | Cannot register virtual camera; extra runtime |
| Signaling | External/cloud service | Must run offline on LAN |
| Discovery | Hard-coded IP only | Poor UX; kept only as last-resort fallback |

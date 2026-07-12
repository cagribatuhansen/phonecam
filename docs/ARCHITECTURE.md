# Architecture

## System overview

```
   Phone (Android/iOS)                         Windows PC
 ┌──────────────────────┐                ┌──────────────────────────────────────┐
 │ Camera (CameraX /     │                │ PhoneCam.Discovery  (UDP/mDNS)        │
 │ AVFoundation)         │  discovery     │ PhoneCam.Signaling  (WebSocket host)  │
 │  → HW H.264/VP8 enc.  │◄──────────────►│ PhoneCam.Core       (pairing/state)   │
 │ flutter_webrtc        │  signaling     │                                       │
 │  → RTP/DTLS-SRTP      │═══════════════►│ PhoneCam.WebRTC (native libwebrtc)    │
 │ data channel (control)│  media (P2P)   │  → decode → NV12/D3D11 texture        │
 └──────────────────────┘                │        │                              │
                                          │        ├─► WPF preview renderer        │
                                          │        └─► PhoneCam.VirtualCamera (MF) │
                                          │             → "PhoneCam Virtual Camera"│
                                          └──────────────────────────────────────┘
                                                          │
                                Zoom / Teams / Discord / Meet / OBS select the camera
```

- **Signaling and discovery are hosted inside the Windows app.** No external server.
- **Media flows peer-to-peer** over WebRTC. On a LAN, ICE picks **host candidates**;
  no STUN/TURN is required.
- **Control** (torch, focus, camera switch, quality, latency ping) rides a **WebRTC
  data channel**, not the video frames.

## Windows components (this repo)

| Project | Responsibility | Status |
|---------|----------------|--------|
| `PhoneCam.Core` | Protocol models & codec, connection state machine, adaptive quality, pairing crypto, replay guard, rate limiter, DPAPI storage | **Built + tested** |
| `PhoneCam.Signaling` | `HttpListener` WebSocket server, per-connection framing/limits, `SessionCoordinator` policy (auth gating, replay, heartbeats, routing) | **Built + tested** |
| `PhoneCam.Discovery` | UDP broadcast responder/client, NIC ranking (filters Hyper-V/Docker/WSL/VPN) | **Built + tested** |
| `PhoneCam.Host` | Headless runnable host wiring the above; prints PIN + QR payload | **Built + runs** |
| `PhoneCam.WebRTC` | P/Invoke wrapper over native libwebrtc: receive, decode, deliver frames | Source + interface; native build required |
| `PhoneCam.VirtualCamera` | Managed wrapper over the Media Foundation virtual camera frame source | Source + docs; native build required |
| `PhoneCam.Desktop` | WPF dark-theme UI, view models, DI composition root | Specified; build with `-r win-x64` |

## Frame pipeline (target, zero-copy oriented)

1. Phone camera produces a native frame (YUV/`CVPixelBuffer`/`Image`).
2. **Hardware** encoder (MediaCodec / VideoToolbox) encodes H.264 (VP8 fallback).
3. WebRTC sends RTP over DTLS-SRTP.
4. Native libwebrtc on Windows decodes (hardware where available) into **NV12**.
5. Decoded frame kept in a **D3D11 texture / pooled native buffer** (no per-frame
   managed allocation; buffer pooling).
6. Preview renderer samples the texture (only if preview is enabled).
7. Virtual-camera producer converts to the format the Frame Server wants (NV12),
   preserving aspect ratio (letterbox/crop), applying rotation/mirror, with correct
   timestamps.
8. Frame handed to Media Foundation → consumer apps see "PhoneCam Virtual Camera".

Preview and virtual-camera legs are independent: either can run without the other.

## Threading model

- Signaling I/O is fully async (`HttpListener` + `WebSocket`), one receive loop per
  connection; sends are serialized per connection by a `SemaphoreSlim`.
- The state machine is lock-guarded and is the single source of truth for lifecycle.
- Native frame callbacks marshal onto a dedicated media thread; the UI thread only
  ever receives already-prepared textures/bitmaps (never blocks on media).
- All long-running loops honor `CancellationToken`; disposal is deterministic
  (`IAsyncDisposable`).

## Discovery detail

- **UDP broadcast** (implemented): phone broadcasts a `DiscoveryProbe`; host replies
  unicast with a `DiscoveryBeacon` (name, address, port, hostId). Deduped by hostId.
- **mDNS/DNS-SD** (`_phonecam._tcp.local`): recommended primary for iOS Bonjour. The
  Windows host advertises via `Makaretu.Dns` (MIT). iOS declares the service in
  `Info.plist` (`NSBonjourServices`) and needs the Local Network permission.
- **QR**: `QrPairingPayload` (host+port+PIN) rendered on the PC, scanned by the phone.
- **Manual IP**: final fallback.

## Reconnection

`Streaming → Reconnecting` triggers **ICE restart** first; if that fails, the
signaling session is rebuilt. A valid stored device token means the user is **not**
asked for the PIN again. Backoff is exponential with full jitter and a hard cap
(`ReconnectBackoff`), user-cancellable, and never an infinite tight loop. The virtual
camera keeps emitting a standby frame throughout.

# Performance

## Latency budget (target, not guaranteed)

On a clean 5 GHz Wi-Fi network the end-to-end glass-to-glass target is **100–200 ms**,
measured live in the app (never presented as a guarantee). Rough breakdown:

| Stage | Typical |
|-------|---------|
| Camera capture + HW encode (phone) | 15–35 ms |
| Network (LAN, one hop) | 2–10 ms |
| Jitter buffer + HW decode (PC) | 20–60 ms |
| Color convert + virtual camera handoff | 3–10 ms |
| Consumer app intake | app-dependent |

## Measuring it

Latency is measured over the **WebRTC data channel**, not by embedding pixels: the
phone stamps a monotonic send time, the host echoes it, RTT/2 plus decode delay gives
an estimate shown on the Windows stats panel alongside RTT, jitter, packet loss,
encode/decode FPS, sent/received bitrate, dropped frames and decoder latency.

## Zero-copy frame pipeline

- Decoded frames live in **D3D11 textures / pooled NV12 buffers**; no per-frame
  managed `Bitmap` allocation.
- **Buffer/object pooling** for the NV12 ring shared with the virtual camera.
- Single color-space conversion; avoid YUV→RGB→YUV round trips.
- Preview and virtual-camera legs are independent — disable preview to save GPU when
  only the virtual camera is needed, and vice-versa.
- Hardware decode (D3D11VA / MF) preferred; software decode is the fallback.

## Adaptive quality

`QualityController` (tested) picks among Low(360p30) / Balanced(720p30) /
High(1080p30) / Ultra(1080p60, capability-gated):

- **Downgrades immediately** on sustained packet loss, high RTT/jitter, encoder frame
  drops, decoder falling behind, thermal throttling, or weak Wi-Fi.
- **Upgrades conservatively**: requires a stable window of clean samples **and** a
  cooldown to elapse — hysteresis prevents oscillation.
- Ultra is only reachable on devices that advertise 60 fps capability.

## Long-run stability

- Deterministic disposal (`IAsyncDisposable`), `CancellationToken` throughout, no
  unbounded buffers (size-capped queues, bounded messages).
- Reconnect uses exponential backoff with a hard attempt cap — no busy loops.
- Target: 30 min continuous 720p30 with no meaningful memory growth (see TESTING.md
  manual acceptance #14).

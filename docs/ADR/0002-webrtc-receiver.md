# ADR 0002 — Windows WebRTC receiver: SIPSorcery (managed) over native libwebrtc

- Status: Accepted
- Date: 2026-07-13
- Supersedes the "native libwebrtc" choice in ADR 0001 for the **Windows receive side only**.

## Context

ADR 0001 planned a native libwebrtc bridge for the Windows receiver. Building
libwebrtc requires depot_tools and a multi-hour native build, and ships a large
native binary — none of which is verifiable in the current environment. We need a
receiver that is **buildable and testable here**, fully managed, permissively
licensed, and interoperable with the phone's `flutter_webrtc` sender.

## Decision

Use **SIPSorcery** (MIT) for the Windows WebRTC receiver, with
**SIPSorceryMedia.Encoders** (VP8 via libvpx, BSD) for decode:

- Pure **.NET** — no native build/signing; builds with the .NET 8 SDK already present.
- Implements WebRTC: **Unified Plan**, **trickle ICE**, **host candidates** (LAN, no
  TURN), **DTLS-SRTP**, data channels.
- Actively maintained, permissive (MIT), NuGet-restorable and verified building here.
- **VP8** on the receive path gives a fully managed decode (libvpx). Our protocol
  already lists VP8 as a supported/fallback codec; the phone negotiates VP8 with the
  Windows host. (H.264 hardware decode remains a future optimization via
  SIPSorceryMedia.FFmpeg or a native path, behind the same `IWebRtcReceiver`.)

## Consequences

- The Windows receiver (`PhoneCam.WebRTC.SipSorceryWebRtcReceiver`) is implemented and
  covered by a **loopback integration test** (a second in-process peer sends VP8; the
  receiver decodes to I420 → NV12 and delivers a frame) — real, run-in-CI verification.
- `IWebRtcReceiver` is unchanged as the seam; a native libwebrtc/H.264 implementation
  can replace SIPSorcery later without touching the rest of the app.
- Decoded frames are delivered as managed I420 buffers and converted to NV12 for the
  virtual camera (`PhoneCam.VirtualCamera.Nv12`).
- License stays clean: SIPSorcery MIT, libvpx BSD. (FFmpeg/H.264, if added later, is
  LGPL and would be an optional, separately-documented component.)

# Testing

## Automated (runs today)

```powershell
dotnet test apps\windows\PhoneCam.sln
```

47 tests, all green. Coverage:

**Unit**
- Signaling message serialization / snake_case wire form / round-trip
- JSON robustness: malformed, empty, oversize, version mismatch, unknown type
- Connection state machine: valid/invalid/idempotent transitions + events
- Reconnect backoff: exponential ceiling, jitter bounds, exhaustion, reset
- Quality profile selection: immediate downgrade, hysteresis+cooldown upgrade,
  Ultra gating, thermal hold
- Pairing crypto: PIN format, HMAC proof verify/reject, token uniqueness
- Replay guard: replay + stale-timestamp rejection
- Rate limiter: burst/refill, key independence
- Pairing service: full flow, wrong PIN, no/expired PIN, silent token re-auth,
  brute-force rate limit
- Conformance: `shared/test-vectors` decode/reject + pairing-proof format

**Integration**
- UDP discovery: client discovers a live responder over broadcast
- NIC enumeration without throwing
- WebSocket signaling end-to-end: full pairing handshake over a real `ClientWebSocket`,
  unauthorized-offer rejection, malformed-message resilience (server stays up),
  heartbeat echo, authorized offer reaching the WebRTC layer
- WebRTC receiver (managed): VP8 encode/decode roundtrip, offer -> answer generation
- Frame pipeline: I420 -> NV12 conversion, decoded frame submitted as NV12, standby
  frames pushed when idle

**Manual verifications performed in this repo (Windows 11)**
- `PhoneCamVCam.dll` compiled (MSVC + Win11 SDK), registered, and "PhoneCam Virtual
  Camera" confirmed present in the Windows camera list via `Windows.Devices.Enumeration`
- `PhoneCam.Host` and `PhoneCam.Desktop` each activate the virtual camera while running
  (verified from a separate enumerator process)
- `wix build` produces `PhoneCam.msi`

## Manual acceptance (needs full toolchain + real devices)

1. Install on a clean Windows machine.
2. "PhoneCam Virtual Camera" appears in the camera list.
3. Android phone on the same Wi-Fi finds the PC.
4. Pair via PIN or QR.
5. 720p30 stream starts.
6. Windows preview shows the video.
7. Windows Camera app opens PhoneCam Virtual Camera.
8. Discord selects PhoneCam as camera.
9. Zoom selects PhoneCam as camera.
10. Switching phone cameras keeps the stream alive.
11. Orientation changes rotate correctly.
12. Wi-Fi dropped 5 s then restored → auto-reconnect.
13. Phone disconnect → virtual camera keeps running (standby frame), no crash.
14. 30 min stream → no significant memory leak.
15. App close → camera + ports released.
16. Uninstall → virtual camera removed from the system.

## CI

GitHub Actions (`.github/workflows`) runs restore/build/test for the .NET solution on
`windows-latest` and validates the shared JSON schemas. Native, Flutter, and iOS jobs
are provided as separate workflows gated on toolchain availability (iOS: source
validation / simulator only, unsigned).

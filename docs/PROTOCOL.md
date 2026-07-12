# Signaling Protocol

Transport: **WebSocket** (text frames, UTF-8 JSON) hosted by the Windows app at
`ws://<host>:43100/ws`. Schemas: [`shared/schemas`](../shared/schemas). Canonical
vectors: [`shared/test-vectors`](../shared/test-vectors) (asserted by
`PhoneCam.Tests/Conformance`).

## Envelope

Every message is wrapped in a versioned envelope:

```json
{
  "protocolVersion": 1,
  "messageType": "offer",
  "sessionId": "sess-1",
  "deviceId": "dev-1",
  "timestamp": 1720000000000,
  "nonce": 7,
  "payload": { }
}
```

- `protocolVersion` — integer. A mismatch is rejected with a clear `error`
  (`version_mismatch`); the app never crashes on an old/new peer.
- `nonce` — monotonic per session; replays and stale timestamps are rejected
  (`ReplayGuard`). `nonce = 0` marks pre-pairing traffic that carries no replay state.
- `payload` — parsed lazily into a typed shape; a malformed payload yields `null`,
  never an exception.

## Message types & flow

```
discovery        (UDP/mDNS, out of band)     find hosts
pair_request     phone → host                begin pairing (or present token)
pair_challenge   host → phone                random challenge nonce
pair_confirm     phone → host                HMAC(pin, challenge) proof
pair_success     host → phone                device token issued
session_start    phone → host                present token to authorize streaming
offer            phone → host                WebRTC SDP offer
answer           host → phone                WebRTC SDP answer
ice_candidate    both                        Trickle ICE
stream_config    both                        resolution/fps/bitrate/codec/camera
stream_status    host → phone                ready/paused/error
heartbeat        both                        liveness + RTT probe (echoed)
stats            phone → host                battery/thermal/encoder stats
reconnect_request phone → host               request ICE restart / re-negotiate
disconnect       both                        graceful teardown
error            both                        { code, message }
```

### Pairing handshake

```
phone                         host
  │  pair_request (name,plat)  │
  ├───────────────────────────►│  BeginPairing() shows PIN on PC
  │  pair_challenge (nonce)     │
  │◄───────────────────────────┤
  │  pair_confirm (HMAC proof)  │   proof = base64url(HMAC-SHA256(pin, challenge))
  ├───────────────────────────►│  VerifyProof → mint 256-bit token, store hash
  │  pair_success (token)       │
  │◄───────────────────────────┤
```

Known device path: `pair_request` carries a previously issued `token`; the host
re-authenticates silently (`Reauthenticated`) with no PIN.

### Streaming negotiation (post-pairing)

```
phone → session_start(token)      host verifies token → stream_status "ready"
phone → offer(sdp)                host → answer(sdp)
both  → ice_candidate (trickle)   host candidates only on a LAN
                                  → media flows P2P (DTLS-SRTP)
```

Only an **authorized** connection may send `offer`/`answer`/`ice_candidate`/
`stream_config`/`stats`; otherwise the host replies `error{code:"unauthorized"}`.

## Robustness rules (enforced in code)

- Max message size: **256 KiB** (`too_large`).
- JSON nesting depth capped at 32 (stack-exhaustion guard).
- Unknown-but-well-formed `messageType` is ignored (forward-compat), unknown enum
  string is rejected as malformed — neither crashes the host.
- Per-IP token-bucket rate limiting on pairing and on all inbound messages.

## Versioning policy

`protocolVersion` is bumped only on breaking changes. Additive fields are allowed
within a version (clients ignore unknown fields). The host and clients share the
enum/string mapping via `shared/schemas` and the C# `MessageTypeConverter`.

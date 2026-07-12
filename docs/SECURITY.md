# Security

## Threat model

Attacker is another device on the same LAN. Goals: prevent an unauthorized device
from starting a stream, prevent PIN brute-force, prevent replay/injection, and keep
secrets out of logs and off disk in plaintext. Media confidentiality is provided by
WebRTC **DTLS-SRTP** end to end.

## Pairing

- **PIN**: 6-digit, cryptographically random (`RandomNumberGenerator`), valid 2 min,
  single use, shown only on the PC.
- **Challenge/response**: host issues a random 24-byte challenge; phone returns
  `HMAC-SHA256(pin, challenge)`. The PIN itself never crosses the wire. Verification
  is constant-time.
- **Device token**: on success the host mints a **256-bit** random token, returns it
  to the phone, and stores only its **SHA-256 hash**. Future connects present the
  token for silent re-auth. Tokens are unguessable and per device.
- **Revocation**: the user removes a paired device in the Windows UI; its stored hash
  is deleted and the token stops working immediately.

## Anti-abuse

- **Rate limiting** (token bucket, per remote IP): pairing (5 burst, ~1/6 s refill)
  makes 6-digit brute force infeasible within the PIN lifetime; general signaling is
  bounded (60 burst, 20/s).
- **Replay protection**: monotonic per-session `nonce` + timestamp freshness window
  (±30 s). Stale or out-of-order messages are dropped.
- **Authorization gating**: WebRTC negotiation messages are refused
  (`unauthorized`) unless the connection completed pairing or presented a valid token.
- **Input hardening**: all inbound JSON is size-limited (256 KiB), depth-limited (32),
  and decoded defensively — malformed input yields a structured `error`, never a crash.

## Storage of secrets

| Platform | Mechanism |
|----------|-----------|
| Windows  | `DpapiPairedDeviceStore`: JSON encrypted with **DPAPI** (`CurrentUser`) + entropy; only token **hashes** stored; atomic write-then-rename |
| Android  | EncryptedSharedPreferences / Keystore (client side) |
| iOS      | Keychain (client side) |

## Logging discipline

The logger **must not** record: PINs, challenges, raw device tokens, or full auth
payloads. State transitions, codec/encoder status, reconnect attempts and errors are
logged. The diagnostic bundle masks secrets before export (see PERFORMANCE/TESTING).
`PairingCrypto` and `PairingService` never emit token material.

## Network exposure

- Bind signaling to the **Private** firewall profile only; Public is blocked by
  default (installer/`setup-windows.ps1`).
- Only the fixed/configurable signaling TCP port and UDP discovery port are opened;
  no broad rules. WebRTC uses ephemeral UDP negotiated per session.
- The host advertises the LAN IP of a **real** adapter, filtering Hyper-V/Docker/
  WSL/VPN/Tailscale interfaces.

## Known limitations

- On a hostile LAN, discovery beacons are visible to all (by design — they carry no
  secret; the PIN/token gate the actual connection).
- First-pairing trust is TOFU via the PIN; a QR scan strengthens it by transferring
  host+port+PIN out of band on the PC screen.

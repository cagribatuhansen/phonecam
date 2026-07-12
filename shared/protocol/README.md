# Shared protocol

The signaling protocol is defined once and consumed by every client:

- **Machine-readable schemas:** [`../schemas`](../schemas) — envelope + payloads (JSON Schema 2020-12).
- **Conformance vectors:** [`../test-vectors`](../test-vectors) — canonical valid/invalid
  messages and the authoritative pairing-proof, asserted by both the C# tests
  (`PhoneCam.Tests/Conformance`) and the Dart tests (`apps/mobile/test`).
- **Prose spec:** [`../../docs/PROTOCOL.md`](../../docs/PROTOCOL.md).

Canonical implementations:
- Windows host (authoritative): `apps/windows/PhoneCam.Core/Protocol`.
- Mobile mirror: `apps/mobile/lib/protocol`.

Any change to message shapes must update the schemas and vectors so the two
implementations stay in lock-step (CI runs both test suites).

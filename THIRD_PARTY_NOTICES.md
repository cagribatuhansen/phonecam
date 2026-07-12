# Third-Party Notices

PhoneCam is MIT-licensed. Every dependency below is a permissive license
(MIT/BSD/Apache-2.0) or a direct OS API. **No GPL/LGPL code is compiled into the
shipping product.** Notably, OBS's virtual camera (GPL-2.0) is **not** used or copied;
PhoneCam calls the Windows `MFCreateVirtualCamera` OS API directly.

## Windows (.NET) — in use in this repo

| Component | License | Notes |
|-----------|---------|-------|
| .NET 8 runtime & BCL | MIT | Microsoft |
| System.Security.Cryptography.ProtectedData | MIT | DPAPI storage |
| xUnit, xunit.runner.visualstudio | Apache-2.0 / MIT | tests only, not shipped |
| Microsoft.NET.Test.Sdk | MIT | tests only |

## Windows — planned for full build (permissive)

| Component | License | Purpose | Maintenance check |
|-----------|---------|---------|-------------------|
| libwebrtc (Google) | BSD-3-Clause | WebRTC receive/decode | actively maintained by Google/Chromium |
| Makaretu.Dns (mDNS) | MIT | DNS-SD advertising | evaluate last-commit before adopting |
| Serilog | Apache-2.0 | structured logging | actively maintained |
| WiX Toolset v4 | MS-RL/OSS | installer | actively maintained |
| Windows SDK / Media Foundation / Direct3D 11 | OS API | virtual camera, decode | n/a |

> Before pinning a specific libwebrtc wrapper, evaluate: last update, open issues,
> Windows x64/ARM64 support, .NET version support, native binary distribution, and
> license. Prefer a current libwebrtc native build or an actively maintained wrapper;
> do not adopt a deprecated one. (Requirement tracked in ADR 0001.)

## Mobile — planned for full build (permissive)

| Component | License | Purpose |
|-----------|---------|---------|
| Flutter SDK | BSD-3-Clause | app framework |
| flutter_webrtc | BSD-3-Clause / MIT | WebRTC (wraps libwebrtc + HW encoders) |
| CameraX (AndroidX) | Apache-2.0 | Android capture |
| AVFoundation | OS API (Apple) | iOS capture |
| qr_flutter / mobile_scanner | BSD/MIT | QR render/scan |

## GPL policy

If any GPL/LGPL dependency is ever proposed, its effect on the whole product must be
called out explicitly in an ADR before adoption. The current design deliberately
avoids it so the product can remain MIT.

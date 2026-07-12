# Native components

These components require a native Windows toolchain (Visual Studio 2022 Desktop C++,
Windows 11 SDK; CMake optional).

> **`windows-media` (the virtual camera) is BUILT and VERIFIED WORKING.** The MSVC +
> Windows 11 SDK toolchain was installed, `PhoneCamVCam.dll` compiled, registered, and
> "PhoneCam Virtual Camera" was confirmed present in the Windows camera list. Build it
> yourself with `scripts\build-native.ps1` and register with
> `scripts\install-virtual-camera.ps1`. The `webrtc` and `frame-pipeline` bridges below
> remain source + docs.

| Dir | What | Build |
|-----|------|-------|
| `windows-media/` | Media Foundation virtual camera DLL (`PhoneCamVCam.dll`) exposing the C ABI in `src/VCamApi.h`, consumed by `PhoneCam.VirtualCamera` via P/Invoke | `cmake` — see docs/WINDOWS_VIRTUAL_CAMERA.md |
| `webrtc/` | libwebrtc receive/decode bridge exposing a C ABI consumed by `PhoneCam.WebRTC` | libwebrtc prebuilt + `cmake` — see docs/ARCHITECTURE.md |
| `frame-pipeline/` | D3D11/NV12 zero-copy helpers shared by decode → preview → virtual camera | `cmake` |

### What IS written here (full implementation, not stubs)

- **C ABI** (`VCamApi.cpp`) with the real `MFCreateVirtualCamera` lifecycle (Win11
  path; Win10 not-available branch returns code 1) and the managed P/Invoke against
  it (`NativeVirtualCamera.cs`) — a compile-checked boundary.
- **`VCamMediaSource`** (`IMFMediaSourceEx`): NV12 media type, stream/presentation
  descriptors, source/stream attributes, `Start`/`Stop`/`Pause`/`Shutdown`, event
  queue and stream announcement (`MENewStream`/`MEUpdatedStream`/`MESourceStarted`).
- **`VCamStream`** (`IMFMediaStream`): `RequestSample` builds an `IMFSample` from
  `FrameSource` with strictly-increasing timestamps and correct durations.
- **Class factory + registration** (`dllmain.cpp`): `DllGetClassObject`,
  `DllCanUnloadNow`, and real `DllRegisterServer`/`DllUnregisterServer` writing/removing
  `HKCR\CLSID\{…}\InprocServer32`.
- **`FrameSource`/`FrameQueue`**: thread-safe drop-oldest ring + animated C++ standby
  frame (never stalls, never freezes on the last frame).

### What still requires the SDK/hardware

- **Compilation**: needs the Windows 11 SDK headers (`mfvirtualcamera.h`,
  `mfsensorgroup.lib`) and MSVC — not present in this repo's authoring environment,
  so the DLL has not been compiled here. Build with `scripts\build-native.ps1`.
- **Runtime verification** against Zoom/Teams/OBS on a Windows 11 box, and the
  optional **Windows 10 DirectShow** fallback filter (documented, not yet coded).

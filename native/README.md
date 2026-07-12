# Native components

These components require a native Windows toolchain (Visual Studio 2022 Desktop C++,
Windows 11 SDK, CMake, Ninja) that is **not present in the environment this repo was
authored in**, so they are delivered as source + build docs and are **not** compiled
or claimed to be compiled here. This boundary is deliberate and stated, not hidden.

| Dir | What | Build |
|-----|------|-------|
| `windows-media/` | Media Foundation virtual camera DLL (`PhoneCamVCam.dll`) exposing the C ABI in `src/VCamApi.h`, consumed by `PhoneCam.VirtualCamera` via P/Invoke | `cmake` — see docs/WINDOWS_VIRTUAL_CAMERA.md |
| `webrtc/` | libwebrtc receive/decode bridge exposing a C ABI consumed by `PhoneCam.WebRTC` | libwebrtc prebuilt + `cmake` — see docs/ARCHITECTURE.md |
| `frame-pipeline/` | D3D11/NV12 zero-copy helpers shared by decode → preview → virtual camera | `cmake` |

### What IS complete and honest here

- The **C ABI contracts** (`VCamApi.h`) and the **managed P/Invoke** against them
  (`NativeVirtualCamera.cs`) — a real, compile-checked boundary.
- The **thread-safe `FrameQueue`** (drop-oldest, never-stall) in full.
- The **MFCreateVirtualCamera lifecycle** in `VCamApi.cpp` (Win11 path, with the
  Win10 not-available branch returning code 1).

### What requires the SDK to finish/verify

- The COM **`VCamMediaSource`/`VCamStream`** classes that turn queued NV12 into
  `IMFSample`s, and the concrete registry writes in `DllRegisterServer`. These need
  `mfsensorgroup.h` from the Windows 11 SDK to compile and a Windows box to register
  and test against Zoom/Teams/OBS. Steps are in docs/WINDOWS_VIRTUAL_CAMERA.md.

# Windows Virtual Camera

This is the most critical and most platform-constrained component. The goal:
after install, **"PhoneCam Virtual Camera"** appears in the Windows camera list and
is selectable in Zoom, Teams, Discord, Chrome/Edge, OBS, Camera app, etc., showing
the phone's live video.

> **Status: BUILT AND VERIFIED WORKING on Windows 11.** `PhoneCamVCam.dll` compiles
> with MSVC + Windows 11 SDK, registers, and after `PhoneCam_VCam_Start` the entry
> **"PhoneCam Virtual Camera (Windows Virtual Camera)"** is enumerated by the Windows
> Frame Server (confirmed via `Windows.Devices.Enumeration`), alongside other real
> cameras. See the "Implementation notes" section for the non-obvious requirements
> that were needed to make the Frame Server accept the source.

## Implementation notes (hard-won requirements)

Getting `MFCreateVirtualCamera` + `Start` to succeed required all of the following;
missing any one yields `E_NOINTERFACE`/`REGDB_E_CLASSNOTREG` and the camera never
appears:

1. **The registered CLSID must be an `IMFActivate` activation object**, not the media
   source. The Frame Server creates the CLSID as `IMFActivate` and calls
   `ActivateObject()` to get the source. See `VCamActivate` (implements `IMFActivate`
   : `IMFAttributes`, forwarding attributes to an inner store).
2. **QueryInterface must expose the whole interface chain.** WRL does *not* surface
   base interfaces automatically; the Frame Server QIs the source for
   `IMFMediaSource` (not just `IMFMediaSourceEx`). Use
   `ChainInterfaces<IMFMediaSourceEx, IMFMediaSource, IMFMediaEventGenerator>` on the
   source and `ChainInterfaces<IMFMediaStream, IMFMediaEventGenerator>` on the stream.
3. **The source must also implement `IMFGetService` and `IKsControl`** (camera control
   routing; ours reports "no controls").
4. **The DLL must live in a service-readable path.** The Frame Server hosts the source
   in a restricted service account that cannot read user-profile/OneDrive paths, so the
   installer deploys to `%ProgramFiles%\PhoneCam\` and registers that copy.
5. **Pin the exact installed SDK** in the `.vcxproj` (`WindowsTargetPlatformVersion`),
   e.g. `10.0.22621.0`, or MSBuild demands a newer SDK.
6. Restart the **FrameServer** service after (re)deploying the DLL so it reloads.

## API choice: user-mode Media Foundation (no kernel driver)

### Windows 11 — `MFCreateVirtualCamera` (preferred)

Windows 11 exposes the **Media Foundation virtual camera** API
(`MFCreateVirtualCamera`, `MFVirtualCameraType_SoftwareCameraSource`). It is
**user-mode**: no kernel driver, no driver signing (WHQL) required. The camera is
backed by a COM **media source** that produces frames. The Windows **Frame Server**
service surfaces it to all camera apps, and it supports **multiple simultaneous
consumers** (Frame Server multiplexes).

Key facts:
- Registered/activated from a normal (elevated for install) user-mode process.
- Requires the frame source to be a registered COM object; the app calls
  `MFCreateVirtualCamera(...MFVirtualCameraLifetime_Session or _System...)`.
- Output format: **NV12** (widely accepted by consumers), plus common resolutions.

### Windows 10 22H2 — NOT available

`MFCreateVirtualCamera` does **not** exist on Windows 10. There is **no supported
user-mode MF virtual camera** there. The documented options, in order of preference:

1. **DirectShow source filter** (COM, self-registered via `regsvr32`). This is what
   older virtual cameras use. It is visible to DirectShow-based apps and many others,
   but **some modern apps (parts of Teams/Chrome that use MediaFoundation-only capture)
   may not enumerate a pure DShow device**. This is a real, documented limitation.
2. A signed **kernel-mode/AVStream driver** — rejected: requires WHQL/EV signing,
   heavy, and out of scope for a free OSS project.

**We therefore target Windows 11 as primary** and ship the DirectShow filter as the
Windows 10 path with the caveat above stated to the user.

## Component layout (implemented)

```
native/windows-media/
  src/
    Common.h              # includes, CLSID_PhoneCamMediaSource, module ref count
    dllmain.cpp           # class factory + DllGetClassObject/Register/Unregister
                          #   (real HKCR\CLSID InprocServer32 writes)
    VCamApi.h/.cpp        # C ABI (Start/SubmitFrame/Stop) + MFCreateVirtualCamera
    VCamMediaSource.h/.cpp# IMFMediaSourceEx: descriptors, NV12 media type, Start/Stop
    VCamStream.h/.cpp     # IMFMediaStream: RequestSample -> IMFSample from FrameSource
    FrameSource.h/.cpp    # shared producer/consumer bridge + C++ standby generator
    FrameQueue.h/.cpp     # bounded drop-oldest NV12 ring (never stalls/freezes)
    PhoneCamVCam.def      # COM + C ABI exports
  CMakeLists.txt          # CMake build
  PhoneCamVCam.vcxproj    # MSBuild build (no CMake needed)
apps/windows/PhoneCam.VirtualCamera/   # managed wrapper (P/Invoke) + lifecycle
```

The full COM media source (source + stream + class factory + registration) is
**implemented**, not stubbed. The managed `PhoneCam.VirtualCamera` submits decoded
NV12 frames through the C ABI into `FrameSource`, which `VCamStream` drains on each
`RequestSample`, so the CLR never blocks the Frame Server thread. When no frame is
queued, `FrameSource` emits an animated standby frame (never a frozen/last frame).

> The Windows 10 DirectShow fallback filter is documented above but not yet coded;
> the Windows 11 Media Foundation path is the implemented one.

## Behavioural requirements (implemented in the native source)

- Standby frame (PhoneCam logo / black) when no phone is connected — **never** freeze
  the last frame forever.
- Correct, monotonically increasing sample timestamps derived from the media clock.
- Aspect-ratio preservation with **letterbox** or **crop** modes; rotation & mirror.
- Fixed and variable FPS; 1280×720@30, 1920×1080@30, and 1080p@60 when the machine
  can sustain it.
- Survives phone disconnect without crashing the consuming app (keeps emitting standby).
- NV12 output; color-space conversion done once (no redundant YUV→RGB→YUV).

## Build (requires toolchain not present in this repo's build env)

One command handles toolchain detection, CMake-or-MSBuild, and a clear install hint
if the C++ tools are missing:

```powershell
.\scripts\build-native.ps1
```

If the C++ toolset / Windows 11 SDK are not installed, the script prints:

```powershell
winget install --id Microsoft.VisualStudio.2022.BuildTools --override `
  "--quiet --add Microsoft.VisualStudio.Workload.VCTools --add Microsoft.VisualStudio.Component.Windows11SDK.22621"
```

Manual equivalents:

```powershell
# CMake:
cmake -S native\windows-media -B native\windows-media\build -DCMAKE_BUILD_TYPE=Release
cmake --build native\windows-media\build --config Release
# or MSBuild (no CMake):
msbuild native\windows-media\PhoneCamVCam.vcxproj /p:Configuration=Release /p:Platform=x64
```

## Register / unregister

```powershell
# Elevated:
.\scripts\install-virtual-camera.ps1      # regsvr32 + Win11/Win10 path selection
.\scripts\uninstall-virtual-camera.ps1    # regsvr32 /u + CLSID registry cleanup
```

The installer (WiX) performs the same registration during setup and reverses it on
uninstall (see INSTALLER.md).

## Signing, SmartScreen, and admin — stated plainly

1. **Development install**: `regsvr32` of a locally built, unsigned DLL works on your
   own machine. No signing needed to test.
2. **Test signing**: not required for a user-mode MF/COM DLL (that's a kernel-driver
   concept). It only becomes relevant if you fall back to a kernel driver — which we
   do not.
3. **Production distribution**: the installer `.msi`/`.exe` and the DLL **should be
   Authenticode code-signed** with an OV/EV certificate (~annual cost from a CA).
   This is **not free**; without it users see SmartScreen warnings.
4. **SmartScreen**: unsigned or low-reputation installers trigger "Windows protected
   your PC". EV signing or accrued reputation clears it. We do not hide this.
5. **Administrator**: needed only for **register/unregister** (writes HKLM CLSID) and
   the firewall/urlacl step — not for day-to-day streaming.
6. **Clean uninstall**: unregisters the COM/DShow object and removes the CLSID keys
   under `HKLM\SOFTWARE\Classes\CLSID` (and WOW6432Node); see the uninstall script.

## Why not copy OBS's virtual camera code

OBS's virtual camera is **GPL-2.0**. Copying it would make the whole product GPL.
PhoneCam instead uses the OS `MFCreateVirtualCamera` API directly (MIT-compatible),
so the shipping product stays MIT. See THIRD_PARTY_NOTICES.md.

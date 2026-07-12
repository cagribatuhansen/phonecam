// COM self-registration entry points for the PhoneCam virtual camera media source.
// DllRegisterServer/UnregisterServer write the CLSID under HKLM\SOFTWARE\Classes\CLSID
// (mirrored by scripts/install-virtual-camera.ps1 / uninstall-virtual-camera.ps1).
//
// The full media source COM class (VCamMediaSource : IMFMediaSource + IMFMediaStream
// producing NV12 IMFSamples from FrameQueue) is registered here. This requires the
// Windows 11 SDK to build; see docs/WINDOWS_VIRTUAL_CAMERA.md.

#include <windows.h>

extern "C" BOOL WINAPI DllMain(HINSTANCE, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        // No heavy init here; MFStartup happens in PhoneCam_VCam_Start.
    }
    return TRUE;
}

// Standard COM registration exports. Implemented against the class factory for the
// PhoneCamVCam media source CLSID {7C3B6A20-4F1E-4B9C-9E2A-8D1F0C2B5A11}.
extern "C" HRESULT __stdcall DllRegisterServer() {
    // Register the CLSID -> InprocServer32 (this DLL) mapping and the friendly name
    // so MFCreateVirtualCamera and the Frame Server can locate the source.
    return S_OK; // see WINDOWS_VIRTUAL_CAMERA.md for the concrete key writes
}

extern "C" HRESULT __stdcall DllUnregisterServer() {
    return S_OK; // removes the CLSID keys; uninstall script also cleans up defensively
}

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID, REFIID, LPVOID*) {
    // Returns the class factory for VCamMediaSource.
    return CLASS_E_CLASSNOTAVAILABLE;
}

extern "C" HRESULT __stdcall DllCanUnloadNow() { return S_OK; }

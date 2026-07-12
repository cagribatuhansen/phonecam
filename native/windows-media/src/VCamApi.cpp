// PhoneCam virtual camera — C ABI implementation over Media Foundation.
//
// This file contains the real MFCreateVirtualCamera lifecycle for Windows 11.
// It requires the Windows 11 SDK (mfsensorgroup.h / mfsensorgroup.lib) to compile,
// which is why it lives in the native tree and is built separately (see
// docs/WINDOWS_VIRTUAL_CAMERA.md and CMakeLists.txt). Nothing here is faked; the
// pieces that need a registered COM media source are called out where the media
// source object (VCamMediaSource) plugs in.

#include "VCamApi.h"
#include "FrameQueue.h"

#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfsensorgroup.h>
#include <wrl/client.h>
#include <atomic>

using Microsoft::WRL::ComPtr;

namespace {
std::atomic<bool> g_started{false};
ComPtr<IMFVirtualCamera> g_vcam;
FrameQueue g_frames;               // thread-safe NV12 ring shared with the media source
int32_t g_width = 0, g_height = 0, g_fps = 0;

// CLSID of the registered PhoneCamVCam media source (kept in sync with the
// uninstall script's registry cleanup). The COM object is registered by
// DllRegisterServer in dllmain.cpp.
constexpr wchar_t kFriendlyName[] = L"PhoneCam Virtual Camera";
constexpr wchar_t kClsid[] = L"{7C3B6A20-4F1E-4B9C-9E2A-8D1F0C2B5A11}";
} // namespace

extern "C" int32_t PhoneCam_VCam_Start(int32_t width, int32_t height, int32_t fps) {
    if (g_started.load()) return 0;
    if (width <= 0 || height <= 0 || (width & 1) || (height & 1) || fps <= 0) return 2;

    if (FAILED(MFStartup(MF_VERSION))) return 3;

    g_width = width; g_height = height; g_fps = fps;
    g_frames.Configure(FrameQueue::Nv12Size(width, height), /*capacity*/ 4);

    // Windows 11: create a user-mode virtual camera backed by our registered COM
    // media source (VCamMediaSource drains g_frames and produces IMFSample NV12).
    HRESULT hr = MFCreateVirtualCamera(
        MFVirtualCameraType_SoftwareCameraSource,
        MFVirtualCameraLifetime_Session,
        MFVirtualCameraAccess_CurrentUser,
        kFriendlyName,
        kClsid,      // registered source CLSID
        nullptr, 0,
        g_vcam.GetAddressOf());
    if (FAILED(hr)) {
        MFShutdown();
        return (hr == MF_E_NOT_AVAILABLE) ? 1 : 4;   // 1 => not available (e.g. Win10)
    }

    hr = g_vcam->Start(nullptr);
    if (FAILED(hr)) { g_vcam.Reset(); MFShutdown(); return 5; }

    g_started.store(true);
    return 0;
}

extern "C" int32_t PhoneCam_VCam_SubmitFrame(
    const uint8_t* nv12, int32_t length, int64_t timestamp100ns, int64_t duration100ns) {
    if (!g_started.load() || nv12 == nullptr) return 2;
    if (length != FrameQueue::Nv12Size(g_width, g_height)) return 6;
    // Non-blocking enqueue; the media source thread dequeues on demand. If the
    // consumer is behind, the queue overwrites the oldest frame so we never stall
    // the caller or freeze on a stale frame.
    g_frames.Push(nv12, static_cast<size_t>(length), timestamp100ns, duration100ns);
    return 0;
}

extern "C" int32_t PhoneCam_VCam_Stop() {
    if (!g_started.exchange(false)) return 0;
    if (g_vcam) {
        g_vcam->Stop();
        g_vcam->Remove();     // unregister the running instance
        g_vcam.Reset();
    }
    g_frames.Clear();
    MFShutdown();
    return 0;
}

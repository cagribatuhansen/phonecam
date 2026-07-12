// PhoneCam virtual camera — C ABI implementation over Media Foundation.
//
// This drives the Windows 11 MFCreateVirtualCamera lifecycle and feeds decoded
// NV12 frames from the managed side (PhoneCam.VirtualCamera) into the shared
// FrameSource, which the registered media source (VCamMediaSource/VCamStream)
// drains. Requires the Windows 11 SDK (mfvirtualcamera.h / mfsensorgroup.lib).

#include "VCamApi.h"
#include "Common.h"
#include "FrameSource.h"

#include <atomic>

namespace {
std::atomic<bool> g_started{false};
ComPtr<IMFVirtualCamera> g_vcam;
int32_t g_width = 0, g_height = 0, g_fps = 0;
std::atomic<int32_t> g_lastHr{0};
} // namespace

// Diagnostic: returns the HRESULT of the last failing Media Foundation call.
extern "C" int32_t PhoneCam_VCam_LastHResult() { return g_lastHr.load(); }

// Diagnostic: writes the last IID QueryInterface rejected into 'out'.
extern "C" void PhoneCam_VCam_LastMissingIID(GUID* out) { if (out) *out = g_lastFailedIID; }

extern "C" int32_t PhoneCam_VCam_Start(int32_t width, int32_t height, int32_t fps)
{
    if (g_started.load()) return 0;
    if (width <= 0 || height <= 0 || (width & 1) || (height & 1) || fps <= 0) return 2;

    if (FAILED(MFStartup(MF_VERSION))) return 3;

    g_width = width; g_height = height; g_fps = fps;
    FrameSource::Instance().SetFormat(width, height, fps);

    wchar_t clsidStr[64]{};
    if (StringFromGUID2(CLSID_PhoneCamMediaSource, clsidStr, ARRAYSIZE(clsidStr)) == 0)
    {
        MFShutdown();
        return 4;
    }

    // Windows 11 user-mode virtual camera backed by our registered media source.
    HRESULT hr = MFCreateVirtualCamera(
        MFVirtualCameraType_SoftwareCameraSource,
        MFVirtualCameraLifetime_Session,
        MFVirtualCameraAccess_CurrentUser,
        kPhoneCamFriendlyName,
        clsidStr,
        nullptr, 0,
        g_vcam.GetAddressOf());
    if (FAILED(hr))
    {
        g_lastHr.store(hr);
        MFShutdown();
        return (hr == MF_E_NOT_AVAILABLE) ? 1 : 4;   // 1 => not available (e.g. Win10)
    }

    hr = g_vcam->Start(nullptr);
    if (FAILED(hr)) { g_lastHr.store(hr); g_vcam.Reset(); MFShutdown(); return 5; }

    g_started.store(true);
    return 0;
}

extern "C" int32_t PhoneCam_VCam_SubmitFrame(
    const uint8_t* nv12, int32_t length, int64_t timestamp100ns, int64_t duration100ns)
{
    if (!g_started.load() || nv12 == nullptr) return 2;
    if (static_cast<size_t>(length) != FrameQueue::Nv12Size(g_width, g_height)) return 6;
    // Non-blocking: FrameSource drops the oldest frame if the consumer is behind,
    // so we never stall the caller or freeze on a stale frame.
    FrameSource::Instance().PushNv12(nv12, static_cast<size_t>(length), timestamp100ns, duration100ns);
    return 0;
}

extern "C" int32_t PhoneCam_VCam_Stop()
{
    if (!g_started.exchange(false)) return 0;
    if (g_vcam)
    {
        g_vcam->Stop();
        g_vcam->Remove();
        g_vcam.Reset();
    }
    FrameSource::Instance().Reset();
    MFShutdown();
    return 0;
}

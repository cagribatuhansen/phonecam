#pragma once

// Shared includes, module ref-count and the PhoneCam virtual camera CLSID.
// Target: Windows 11 SDK (Media Foundation user-mode virtual camera).

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <combaseapi.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <mfobjects.h>
#include <mfvirtualcamera.h>
#include <ks.h>
#include <ksmedia.h>
#include <ksproxy.h>
#include <wrl/client.h>
#include <wrl/implements.h>
#include <atomic>
#include <mutex>

using Microsoft::WRL::ComPtr;
using Microsoft::WRL::RuntimeClass;
using Microsoft::WRL::RuntimeClassFlags;
using Microsoft::WRL::ClassicCom;
using Microsoft::WRL::FtmBase;

// {7C3B6A20-4F1E-4B9C-9E2A-8D1F0C2B5A11}
// Must stay in sync with scripts/uninstall-virtual-camera.ps1.
// Defined as an inline const (C++17) so it is emitted exactly once across all
// translation units without needing INITGUID/DEFINE_GUID.
inline const GUID CLSID_PhoneCamMediaSource =
    { 0x7c3b6a20, 0x4f1e, 0x4b9c, { 0x9e, 0x2a, 0x8d, 0x1f, 0x0c, 0x2b, 0x5a, 0x11 } };

extern std::atomic<long> g_moduleRefCount;
extern GUID g_lastFailedIID;   // diagnostic: last IID that QueryInterface rejected

inline void DllAddRef()  { g_moduleRefCount.fetch_add(1, std::memory_order_relaxed); }
inline void DllRelease() { g_moduleRefCount.fetch_sub(1, std::memory_order_relaxed); }

// Friendly name shown in the Windows camera list.
inline constexpr wchar_t kPhoneCamFriendlyName[] = L"PhoneCam Virtual Camera";

// Default output format. NV12 is the format Windows camera consumers most reliably
// accept. Frames pushed by the app must match the active width*height.
// MFVideoFormat_NV12 is an extern const GUID, not a constant expression, so this
// must be const (not constexpr).
inline const GUID       kOutputSubtype      = MFVideoFormat_NV12;
inline constexpr UINT32 kDefaultWidth       = 1280;
inline constexpr UINT32 kDefaultHeight      = 720;
inline constexpr UINT32 kDefaultFpsNum      = 30;
inline constexpr UINT32 kDefaultFpsDen      = 1;

#define RETURN_IF_FAILED(expr) do { HRESULT _hr = (expr); if (FAILED(_hr)) return _hr; } while (0)
#define RETURN_HR_IF_NULL(ptr, hr) do { if ((ptr) == nullptr) return (hr); } while (0)

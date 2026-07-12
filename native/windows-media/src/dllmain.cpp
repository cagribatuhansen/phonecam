// COM module entry points and class factory for the PhoneCam virtual camera media
// source. Registers CLSID_PhoneCamMediaSource as an in-proc COM server so
// MFCreateVirtualCamera and the Windows Frame Server can instantiate it.
//
// Requires the Windows 11 SDK to compile (Media Foundation + mfvirtualcamera.h).

#include "Common.h"
#include "VCamActivate.h"
#include <new>
#include <string>

std::atomic<long> g_moduleRefCount{0};
GUID g_lastFailedIID = {};
static HMODULE g_module = nullptr;

// ---- Class factory ---------------------------------------------------------

class VCamClassFactory : public RuntimeClass<
    RuntimeClassFlags<ClassicCom>, IClassFactory>
{
public:
    IFACEMETHODIMP CreateInstance(IUnknown* outer, REFIID riid, void** ppv) override
    {
        RETURN_HR_IF_NULL(ppv, E_POINTER);
        *ppv = nullptr;
        if (outer != nullptr) return CLASS_E_NOAGGREGATION;

        // The Frame Server expects the registered CLSID to be an IMFActivate that
        // produces the media source via ActivateObject().
        ComPtr<VCamActivate> activate;
        RETURN_IF_FAILED(Microsoft::WRL::MakeAndInitialize<VCamActivate>(&activate));
        return activate.CopyTo(riid, ppv);
    }

    IFACEMETHODIMP LockServer(BOOL lock) override
    {
        if (lock) DllAddRef(); else DllRelease();
        return S_OK;
    }
};

// ---- DLL exports -----------------------------------------------------------

extern "C" BOOL WINAPI DllMain(HINSTANCE inst, DWORD reason, LPVOID)
{
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_module = inst;
        DisableThreadLibraryCalls(inst);
    }
    return TRUE;
}

extern "C" HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID riid, void** ppv)
{
    RETURN_HR_IF_NULL(ppv, E_POINTER);
    *ppv = nullptr;
    if (clsid != CLSID_PhoneCamMediaSource) return CLASS_E_CLASSNOTAVAILABLE;

    ComPtr<VCamClassFactory> factory = Microsoft::WRL::Make<VCamClassFactory>();
    RETURN_HR_IF_NULL(factory, E_OUTOFMEMORY);
    return factory.CopyTo(riid, ppv);
}

extern "C" HRESULT __stdcall DllCanUnloadNow()
{
    return (g_moduleRefCount.load() == 0) ? S_OK : S_FALSE;
}

static HRESULT WriteKey(HKEY root, const std::wstring& subkey, const wchar_t* name, const std::wstring& value)
{
    HKEY key = nullptr;
    LONG rc = RegCreateKeyExW(root, subkey.c_str(), 0, nullptr, 0, KEY_WRITE, nullptr, &key, nullptr);
    if (rc != ERROR_SUCCESS) return HRESULT_FROM_WIN32(rc);
    rc = RegSetValueExW(key, name, 0, REG_SZ,
        reinterpret_cast<const BYTE*>(value.c_str()),
        static_cast<DWORD>((value.size() + 1) * sizeof(wchar_t)));
    RegCloseKey(key);
    return HRESULT_FROM_WIN32(rc);
}

extern "C" HRESULT __stdcall DllRegisterServer()
{
    wchar_t modulePath[MAX_PATH]{};
    if (GetModuleFileNameW(g_module, modulePath, MAX_PATH) == 0)
        return HRESULT_FROM_WIN32(GetLastError());

    wchar_t clsidStr[64]{};
    if (StringFromGUID2(CLSID_PhoneCamMediaSource, clsidStr, ARRAYSIZE(clsidStr)) == 0)
        return E_FAIL;

    std::wstring base = std::wstring(L"CLSID\\") + clsidStr;
    RETURN_IF_FAILED(WriteKey(HKEY_CLASSES_ROOT, base, nullptr, kPhoneCamFriendlyName));
    std::wstring inproc = base + L"\\InprocServer32";
    RETURN_IF_FAILED(WriteKey(HKEY_CLASSES_ROOT, inproc, nullptr, modulePath));
    RETURN_IF_FAILED(WriteKey(HKEY_CLASSES_ROOT, inproc, L"ThreadingModel", L"Both"));
    return S_OK;
}

extern "C" HRESULT __stdcall DllUnregisterServer()
{
    wchar_t clsidStr[64]{};
    if (StringFromGUID2(CLSID_PhoneCamMediaSource, clsidStr, ARRAYSIZE(clsidStr)) == 0)
        return E_FAIL;
    std::wstring base = std::wstring(L"CLSID\\") + clsidStr;
    RegDeleteTreeW(HKEY_CLASSES_ROOT, base.c_str());
    return S_OK;
}

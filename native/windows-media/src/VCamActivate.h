#pragma once
#include "Common.h"
#include "VCamMediaSource.h"

// Activation object for the PhoneCam virtual camera. MFCreateVirtualCamera and the
// Frame Server instantiate the registered CLSID expecting an IMFActivate; its
// ActivateObject() produces the actual IMFMediaSource. IMFActivate derives from
// IMFAttributes, so every IMFAttributes call is forwarded to an inner store.
class VCamActivate : public RuntimeClass<
    RuntimeClassFlags<ClassicCom>,
    IMFActivate>
{
public:
    VCamActivate() = default;
    HRESULT RuntimeClassInitialize() { return MFCreateAttributes(&m_attrs, 4); }

    // IMFActivate
    IFACEMETHODIMP ActivateObject(REFIID riid, void** ppv) override
    {
        RETURN_HR_IF_NULL(ppv, E_POINTER);
        std::lock_guard<std::mutex> lk(m_lock);
        if (!m_source)
            RETURN_IF_FAILED(Microsoft::WRL::MakeAndInitialize<VCamMediaSource>(&m_source));
        return m_source.CopyTo(riid, ppv);
    }

    IFACEMETHODIMP ShutdownObject() override
    {
        std::lock_guard<std::mutex> lk(m_lock);
        if (m_source) { m_source->Shutdown(); m_source.Reset(); }
        return S_OK;
    }

    IFACEMETHODIMP DetachObject() override
    {
        std::lock_guard<std::mutex> lk(m_lock);
        m_source.Reset();
        return S_OK;
    }

    // IMFAttributes - forward everything to the inner store.
    IFACEMETHODIMP GetItem(REFGUID k, PROPVARIANT* v) override { return m_attrs->GetItem(k, v); }
    IFACEMETHODIMP GetItemType(REFGUID k, MF_ATTRIBUTE_TYPE* t) override { return m_attrs->GetItemType(k, t); }
    IFACEMETHODIMP CompareItem(REFGUID k, REFPROPVARIANT v, BOOL* r) override { return m_attrs->CompareItem(k, v, r); }
    IFACEMETHODIMP Compare(IMFAttributes* a, MF_ATTRIBUTES_MATCH_TYPE m, BOOL* r) override { return m_attrs->Compare(a, m, r); }
    IFACEMETHODIMP GetUINT32(REFGUID k, UINT32* v) override { return m_attrs->GetUINT32(k, v); }
    IFACEMETHODIMP GetUINT64(REFGUID k, UINT64* v) override { return m_attrs->GetUINT64(k, v); }
    IFACEMETHODIMP GetDouble(REFGUID k, double* v) override { return m_attrs->GetDouble(k, v); }
    IFACEMETHODIMP GetGUID(REFGUID k, GUID* v) override { return m_attrs->GetGUID(k, v); }
    IFACEMETHODIMP GetStringLength(REFGUID k, UINT32* l) override { return m_attrs->GetStringLength(k, l); }
    IFACEMETHODIMP GetString(REFGUID k, LPWSTR s, UINT32 n, UINT32* l) override { return m_attrs->GetString(k, s, n, l); }
    IFACEMETHODIMP GetAllocatedString(REFGUID k, LPWSTR* s, UINT32* l) override { return m_attrs->GetAllocatedString(k, s, l); }
    IFACEMETHODIMP GetBlobSize(REFGUID k, UINT32* s) override { return m_attrs->GetBlobSize(k, s); }
    IFACEMETHODIMP GetBlob(REFGUID k, UINT8* b, UINT32 n, UINT32* s) override { return m_attrs->GetBlob(k, b, n, s); }
    IFACEMETHODIMP GetAllocatedBlob(REFGUID k, UINT8** b, UINT32* s) override { return m_attrs->GetAllocatedBlob(k, b, s); }
    IFACEMETHODIMP GetUnknown(REFGUID k, REFIID iid, LPVOID* p) override { return m_attrs->GetUnknown(k, iid, p); }
    IFACEMETHODIMP SetItem(REFGUID k, REFPROPVARIANT v) override { return m_attrs->SetItem(k, v); }
    IFACEMETHODIMP DeleteItem(REFGUID k) override { return m_attrs->DeleteItem(k); }
    IFACEMETHODIMP DeleteAllItems() override { return m_attrs->DeleteAllItems(); }
    IFACEMETHODIMP SetUINT32(REFGUID k, UINT32 v) override { return m_attrs->SetUINT32(k, v); }
    IFACEMETHODIMP SetUINT64(REFGUID k, UINT64 v) override { return m_attrs->SetUINT64(k, v); }
    IFACEMETHODIMP SetDouble(REFGUID k, double v) override { return m_attrs->SetDouble(k, v); }
    IFACEMETHODIMP SetGUID(REFGUID k, REFGUID v) override { return m_attrs->SetGUID(k, v); }
    IFACEMETHODIMP SetString(REFGUID k, LPCWSTR v) override { return m_attrs->SetString(k, v); }
    IFACEMETHODIMP SetBlob(REFGUID k, const UINT8* b, UINT32 n) override { return m_attrs->SetBlob(k, b, n); }
    IFACEMETHODIMP SetUnknown(REFGUID k, IUnknown* u) override { return m_attrs->SetUnknown(k, u); }
    IFACEMETHODIMP LockStore() override { return m_attrs->LockStore(); }
    IFACEMETHODIMP UnlockStore() override { return m_attrs->UnlockStore(); }
    IFACEMETHODIMP GetCount(UINT32* c) override { return m_attrs->GetCount(c); }
    IFACEMETHODIMP GetItemByIndex(UINT32 i, GUID* k, PROPVARIANT* v) override { return m_attrs->GetItemByIndex(i, k, v); }
    IFACEMETHODIMP CopyAllItems(IMFAttributes* dest) override { return m_attrs->CopyAllItems(dest); }

private:
    std::mutex m_lock;
    ComPtr<IMFAttributes> m_attrs;
    ComPtr<VCamMediaSource> m_source;
};

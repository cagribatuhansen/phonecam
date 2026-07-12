#pragma once
#include "Common.h"
#include "VCamStream.h"  // ComPtr<VCamStream> needs the complete type for its dtor

// PhoneCam virtual camera media source. Implements IMFMediaSourceEx so the Windows
// Frame Server can host it as a software camera source (created via
// MFCreateVirtualCamera). Exposes a single NV12 video stream backed by VCamStream.
// ChainInterfaces exposes the full IMFMediaSourceEx -> IMFMediaSource ->
// IMFMediaEventGenerator chain to QueryInterface using a single most-derived vtable
// (WRL does NOT expose base interfaces automatically, and the Frame Server QIs the
// source for IMFMediaSource directly). The Frame Server also QIs IMFGetService and
// IKsControl during activation.
class VCamMediaSource : public RuntimeClass<
    RuntimeClassFlags<ClassicCom>,
    Microsoft::WRL::ChainInterfaces<IMFMediaSourceEx, IMFMediaSource, IMFMediaEventGenerator>,
    IMFGetService,
    IKsControl>
{
public:
    VCamMediaSource() = default;
    HRESULT RuntimeClassInitialize();

    // Diagnostic QI override: records IIDs we fail to answer.
    IFACEMETHODIMP QueryInterface(REFIID riid, void** ppv) override;

    // IMFMediaEventGenerator
    IFACEMETHODIMP BeginGetEvent(IMFAsyncCallback* callback, IUnknown* state) override;
    IFACEMETHODIMP EndGetEvent(IMFAsyncResult* result, IMFMediaEvent** event) override;
    IFACEMETHODIMP GetEvent(DWORD flags, IMFMediaEvent** event) override;
    IFACEMETHODIMP QueueEvent(MediaEventType met, REFGUID guid, HRESULT status, const PROPVARIANT* value) override;

    // IMFMediaSource
    IFACEMETHODIMP GetCharacteristics(DWORD* characteristics) override;
    IFACEMETHODIMP CreatePresentationDescriptor(IMFPresentationDescriptor** pd) override;
    IFACEMETHODIMP Start(IMFPresentationDescriptor* pd, const GUID* timeFormat, const PROPVARIANT* startPos) override;
    IFACEMETHODIMP Stop() override;
    IFACEMETHODIMP Pause() override;
    IFACEMETHODIMP Shutdown() override;

    // IMFMediaSourceEx
    IFACEMETHODIMP GetSourceAttributes(IMFAttributes** attributes) override;
    IFACEMETHODIMP GetStreamAttributes(DWORD streamId, IMFAttributes** attributes) override;
    IFACEMETHODIMP SetD3DManager(IUnknown* manager) override;

    // IMFGetService
    IFACEMETHODIMP GetService(REFGUID guidService, REFIID riid, LPVOID* ppv) override;

    // IKsControl (camera property/method/event routing; no controls supported)
    IFACEMETHODIMP KsProperty(PKSPROPERTY property, ULONG propLen, LPVOID data, ULONG dataLen, ULONG* bytesReturned) override;
    IFACEMETHODIMP KsMethod(PKSMETHOD method, ULONG methodLen, LPVOID data, ULONG dataLen, ULONG* bytesReturned) override;
    IFACEMETHODIMP KsEvent(PKSEVENT evt, ULONG evtLen, LPVOID data, ULONG dataLen, ULONG* bytesReturned) override;

private:
    HRESULT BuildTopology();  // media type + descriptors + stream
    static HRESULT CreateVideoType(UINT32 w, UINT32 h, UINT32 fpsNum, UINT32 fpsDen, IMFMediaType** outType);

    std::mutex m_lock;
    ComPtr<IMFMediaEventQueue> m_eventQueue;
    ComPtr<IMFPresentationDescriptor> m_pd;
    ComPtr<VCamStream> m_stream;
    ComPtr<IMFAttributes> m_sourceAttributes;
    ComPtr<IMFAttributes> m_streamAttributes;
    bool m_shutdown = false;
    bool m_started = false;
};

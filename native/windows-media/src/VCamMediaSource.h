#pragma once
#include "Common.h"

class VCamStream;

// PhoneCam virtual camera media source. Implements IMFMediaSourceEx so the Windows
// Frame Server can host it as a software camera source (created via
// MFCreateVirtualCamera). Exposes a single NV12 video stream backed by VCamStream.
// IMFMediaSourceEx already derives IMFMediaSource -> IMFMediaEventGenerator, so
// listing only the most-derived interface keeps `this` unambiguous while WRL's
// QueryInterface still resolves the whole chain.
class VCamMediaSource : public RuntimeClass<
    RuntimeClassFlags<ClassicCom>,
    IMFMediaSourceEx>
{
public:
    VCamMediaSource() = default;
    HRESULT RuntimeClassInitialize();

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

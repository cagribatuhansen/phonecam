#pragma once
#include "Common.h"

// PhoneCam virtual camera media stream. Implements IMFMediaStream: it owns an event
// queue, exposes the NV12 stream descriptor, and on each RequestSample produces an
// IMFSample from the shared FrameSource with correct timestamp/duration.
// Chain so QueryInterface answers IMFMediaStream AND its IMFMediaEventGenerator
// base (the pipeline QIs the stream for the event generator).
class VCamStream : public RuntimeClass<
    RuntimeClassFlags<ClassicCom>,
    Microsoft::WRL::ChainInterfaces<IMFMediaStream, IMFMediaEventGenerator>>
{
public:
    VCamStream() = default;
    HRESULT RuntimeClassInitialize(IMFMediaSource* source, IMFStreamDescriptor* sd, DWORD streamId);

    // IMFMediaEventGenerator
    IFACEMETHODIMP BeginGetEvent(IMFAsyncCallback* callback, IUnknown* state) override;
    IFACEMETHODIMP EndGetEvent(IMFAsyncResult* result, IMFMediaEvent** event) override;
    IFACEMETHODIMP GetEvent(DWORD flags, IMFMediaEvent** event) override;
    IFACEMETHODIMP QueueEvent(MediaEventType met, REFGUID guid, HRESULT status, const PROPVARIANT* value) override;

    // IMFMediaStream
    IFACEMETHODIMP GetMediaSource(IMFMediaSource** source) override;
    IFACEMETHODIMP GetStreamDescriptor(IMFStreamDescriptor** sd) override;
    IFACEMETHODIMP RequestSample(IUnknown* token) override;

    // Called by the source to drive lifecycle.
    HRESULT Start();
    HRESULT Stop();
    void    Shutdown();

private:
    HRESULT CreateSample(IUnknown* token, IMFSample** outSample);

    std::mutex m_lock;
    ComPtr<IMFMediaSource> m_source;             // weak-ish; released on Shutdown
    ComPtr<IMFStreamDescriptor> m_sd;
    ComPtr<IMFMediaEventQueue> m_eventQueue;
    DWORD m_streamId = 0;
    bool  m_active = false;
    bool  m_shutdown = false;
    LONGLONG m_baseTime = 0;
};

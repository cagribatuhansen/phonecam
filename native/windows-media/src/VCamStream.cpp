#include "VCamStream.h"
#include "FrameSource.h"
#include <vector>

HRESULT VCamStream::RuntimeClassInitialize(IMFMediaSource* source, IMFStreamDescriptor* sd, DWORD streamId)
{
    RETURN_HR_IF_NULL(source, E_POINTER);
    RETURN_HR_IF_NULL(sd, E_POINTER);
    m_source = source;
    m_sd = sd;
    m_streamId = streamId;
    return MFCreateEventQueue(&m_eventQueue);
}

// ---- IMFMediaEventGenerator ------------------------------------------------

IFACEMETHODIMP VCamStream::BeginGetEvent(IMFAsyncCallback* callback, IUnknown* state)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_eventQueue->BeginGetEvent(callback, state);
}

IFACEMETHODIMP VCamStream::EndGetEvent(IMFAsyncResult* result, IMFMediaEvent** event)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_eventQueue->EndGetEvent(result, event);
}

IFACEMETHODIMP VCamStream::GetEvent(DWORD flags, IMFMediaEvent** event)
{
    ComPtr<IMFMediaEventQueue> queue;
    {
        std::lock_guard<std::mutex> lk(m_lock);
        if (m_shutdown) return MF_E_SHUTDOWN;
        queue = m_eventQueue;
    }
    return queue->GetEvent(flags, event); // called outside the lock: may block
}

IFACEMETHODIMP VCamStream::QueueEvent(MediaEventType met, REFGUID guid, HRESULT status, const PROPVARIANT* value)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_eventQueue->QueueEventParamVar(met, guid, status, value);
}

// ---- IMFMediaStream --------------------------------------------------------

IFACEMETHODIMP VCamStream::GetMediaSource(IMFMediaSource** source)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    RETURN_HR_IF_NULL(m_source, E_UNEXPECTED);
    return m_source.CopyTo(source);
}

IFACEMETHODIMP VCamStream::GetStreamDescriptor(IMFStreamDescriptor** sd)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    RETURN_HR_IF_NULL(m_sd, E_UNEXPECTED);
    return m_sd.CopyTo(sd);
}

IFACEMETHODIMP VCamStream::RequestSample(IUnknown* token)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    if (!m_active) return MF_E_INVALIDREQUEST;

    ComPtr<IMFSample> sample;
    RETURN_IF_FAILED(CreateSample(token, &sample));
    // Deliver the sample to the pipeline via the stream's event queue.
    return m_eventQueue->QueueEventParamUnk(MEMediaSample, GUID_NULL, S_OK, sample.Get());
}

HRESULT VCamStream::CreateSample(IUnknown* token, IMFSample** outSample)
{
    auto& fs = FrameSource::Instance();
    std::vector<uint8_t> frame;
    int64_t ts = 0, dur = 0;
    fs.NextFrame(frame, ts, dur);

    ComPtr<IMFMediaBuffer> buffer;
    RETURN_IF_FAILED(MFCreateMemoryBuffer(static_cast<DWORD>(frame.size()), &buffer));

    BYTE* dst = nullptr;
    DWORD maxLen = 0;
    RETURN_IF_FAILED(buffer->Lock(&dst, &maxLen, nullptr));
    memcpy(dst, frame.data(), frame.size());
    HRESULT hr = buffer->Unlock();
    if (SUCCEEDED(hr)) hr = buffer->SetCurrentLength(static_cast<DWORD>(frame.size()));
    RETURN_IF_FAILED(hr);

    ComPtr<IMFSample> sample;
    RETURN_IF_FAILED(MFCreateSample(&sample));
    RETURN_IF_FAILED(sample->AddBuffer(buffer.Get()));
    RETURN_IF_FAILED(sample->SetSampleTime(ts));
    RETURN_IF_FAILED(sample->SetSampleDuration(dur));
    if (token) RETURN_IF_FAILED(sample->SetUnknown(MFSampleExtension_Token, token));

    *outSample = sample.Detach();
    return S_OK;
}

HRESULT VCamStream::Start()
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    m_active = true;
    m_baseTime = 0;
    return m_eventQueue->QueueEventParamVar(MEStreamStarted, GUID_NULL, S_OK, nullptr);
}

HRESULT VCamStream::Stop()
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    m_active = false;
    return m_eventQueue->QueueEventParamVar(MEStreamStopped, GUID_NULL, S_OK, nullptr);
}

void VCamStream::Shutdown()
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return;
    m_shutdown = true;
    m_active = false;
    if (m_eventQueue) { m_eventQueue->Shutdown(); m_eventQueue.Reset(); }
    m_source.Reset();
    m_sd.Reset();
}

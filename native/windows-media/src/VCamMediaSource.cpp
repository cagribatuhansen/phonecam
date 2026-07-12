#include "VCamMediaSource.h"
#include "VCamStream.h"
#include "FrameSource.h"

HRESULT VCamMediaSource::CreateVideoType(UINT32 w, UINT32 h, UINT32 fpsNum, UINT32 fpsDen, IMFMediaType** outType)
{
    ComPtr<IMFMediaType> type;
    RETURN_IF_FAILED(MFCreateMediaType(&type));
    RETURN_IF_FAILED(type->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video));
    RETURN_IF_FAILED(type->SetGUID(MF_MT_SUBTYPE, kOutputSubtype));
    RETURN_IF_FAILED(type->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive));
    RETURN_IF_FAILED(type->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT, TRUE));
    RETURN_IF_FAILED(MFSetAttributeSize(type.Get(), MF_MT_FRAME_SIZE, w, h));
    RETURN_IF_FAILED(MFSetAttributeRatio(type.Get(), MF_MT_FRAME_RATE, fpsNum, fpsDen));
    RETURN_IF_FAILED(MFSetAttributeRatio(type.Get(), MF_MT_PIXEL_ASPECT_RATIO, 1, 1));
    // NV12 default stride = width; sample size = width*height*3/2.
    RETURN_IF_FAILED(type->SetUINT32(MF_MT_DEFAULT_STRIDE, w));
    RETURN_IF_FAILED(type->SetUINT32(MF_MT_SAMPLE_SIZE, w * h * 3 / 2));
    *outType = type.Detach();
    return S_OK;
}

IFACEMETHODIMP VCamMediaSource::QueryInterface(REFIID riid, void** ppv)
{
    HRESULT hr = __super::QueryInterface(riid, ppv);
    if (hr == E_NOINTERFACE)
        g_lastFailedIID = riid;   // lightweight diagnostic, no I/O
    return hr;
}

HRESULT VCamMediaSource::RuntimeClassInitialize()
{
    RETURN_IF_FAILED(MFCreateEventQueue(&m_eventQueue));
    FrameSource::Instance().SetFormat(kDefaultWidth, kDefaultHeight, kDefaultFpsNum);
    return BuildTopology();
}

HRESULT VCamMediaSource::BuildTopology()
{
    ComPtr<IMFMediaType> type;
    RETURN_IF_FAILED(CreateVideoType(kDefaultWidth, kDefaultHeight, kDefaultFpsNum, kDefaultFpsDen, &type));

    IMFMediaType* types[] = { type.Get() };
    ComPtr<IMFStreamDescriptor> sd;
    RETURN_IF_FAILED(MFCreateStreamDescriptor(/*streamId*/ 0, ARRAYSIZE(types), types, &sd));

    ComPtr<IMFMediaTypeHandler> handler;
    RETURN_IF_FAILED(sd->GetMediaTypeHandler(&handler));
    RETURN_IF_FAILED(handler->SetCurrentMediaType(type.Get()));

    // Stream attributes marking this as a color video capture stream.
    RETURN_IF_FAILED(MFCreateAttributes(&m_streamAttributes, 4));
    RETURN_IF_FAILED(m_streamAttributes->SetGUID(MF_DEVICESTREAM_STREAM_CATEGORY, PINNAME_VIDEO_CAPTURE));
    RETURN_IF_FAILED(m_streamAttributes->SetUINT32(MF_DEVICESTREAM_STREAM_ID, 0));
    RETURN_IF_FAILED(m_streamAttributes->SetUINT32(MF_DEVICESTREAM_ATTRIBUTE_FRAMESOURCE_TYPES, MFFrameSourceTypes_Color));

    // Source attributes.
    RETURN_IF_FAILED(MFCreateAttributes(&m_sourceAttributes, 1));

    ComPtr<VCamStream> stream;
    RETURN_IF_FAILED(Microsoft::WRL::MakeAndInitialize<VCamStream>(&stream, this, sd.Get(), 0));
    m_stream = stream;

    IMFStreamDescriptor* sds[] = { sd.Get() };
    RETURN_IF_FAILED(MFCreatePresentationDescriptor(ARRAYSIZE(sds), sds, &m_pd));
    RETURN_IF_FAILED(m_pd->SelectStream(0));
    return S_OK;
}

// ---- IMFMediaEventGenerator ------------------------------------------------

IFACEMETHODIMP VCamMediaSource::BeginGetEvent(IMFAsyncCallback* cb, IUnknown* state)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_eventQueue->BeginGetEvent(cb, state);
}
IFACEMETHODIMP VCamMediaSource::EndGetEvent(IMFAsyncResult* r, IMFMediaEvent** e)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_eventQueue->EndGetEvent(r, e);
}
IFACEMETHODIMP VCamMediaSource::GetEvent(DWORD flags, IMFMediaEvent** e)
{
    ComPtr<IMFMediaEventQueue> queue;
    { std::lock_guard<std::mutex> lk(m_lock); if (m_shutdown) return MF_E_SHUTDOWN; queue = m_eventQueue; }
    return queue->GetEvent(flags, e);
}
IFACEMETHODIMP VCamMediaSource::QueueEvent(MediaEventType met, REFGUID guid, HRESULT status, const PROPVARIANT* v)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_eventQueue->QueueEventParamVar(met, guid, status, v);
}

// ---- IMFMediaSource --------------------------------------------------------

IFACEMETHODIMP VCamMediaSource::GetCharacteristics(DWORD* characteristics)
{
    RETURN_HR_IF_NULL(characteristics, E_POINTER);
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    *characteristics = MFMEDIASOURCE_IS_LIVE;
    return S_OK;
}

IFACEMETHODIMP VCamMediaSource::CreatePresentationDescriptor(IMFPresentationDescriptor** pd)
{
    RETURN_HR_IF_NULL(pd, E_POINTER);
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    RETURN_HR_IF_NULL(m_pd, E_UNEXPECTED);
    return m_pd->Clone(pd);
}

IFACEMETHODIMP VCamMediaSource::Start(IMFPresentationDescriptor* pd, const GUID* /*timeFormat*/, const PROPVARIANT* startPos)
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    RETURN_HR_IF_NULL(pd, E_INVALIDARG);

    // Announce the stream: new on first start, updated on restart.
    ComPtr<IUnknown> streamUnk;
    RETURN_IF_FAILED(m_stream.As(&streamUnk));
    MediaEventType streamEvent = m_started ? MEUpdatedStream : MENewStream;
    RETURN_IF_FAILED(m_eventQueue->QueueEventParamUnk(streamEvent, GUID_NULL, S_OK, streamUnk.Get()));

    RETURN_IF_FAILED(m_stream->Start());

    PROPVARIANT startTime;
    PropVariantInit(&startTime);
    startTime.vt = VT_I8;
    startTime.hVal.QuadPart = (startPos && startPos->vt == VT_I8) ? startPos->hVal.QuadPart : 0;
    HRESULT hr = m_eventQueue->QueueEventParamVar(MESourceStarted, GUID_NULL, S_OK, &startTime);
    PropVariantClear(&startTime);
    RETURN_IF_FAILED(hr);

    m_started = true;
    return S_OK;
}

IFACEMETHODIMP VCamMediaSource::Stop()
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    if (m_stream) m_stream->Stop();
    FrameSource::Instance().Reset();
    return m_eventQueue->QueueEventParamVar(MESourceStopped, GUID_NULL, S_OK, nullptr);
}

IFACEMETHODIMP VCamMediaSource::Pause()
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_eventQueue->QueueEventParamVar(MESourcePaused, GUID_NULL, S_OK, nullptr);
}

IFACEMETHODIMP VCamMediaSource::Shutdown()
{
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return S_OK;
    m_shutdown = true;
    if (m_stream) { m_stream->Shutdown(); m_stream.Reset(); }
    if (m_eventQueue) { m_eventQueue->Shutdown(); m_eventQueue.Reset(); }
    m_pd.Reset();
    return S_OK;
}

// ---- IMFMediaSourceEx ------------------------------------------------------

IFACEMETHODIMP VCamMediaSource::GetSourceAttributes(IMFAttributes** attributes)
{
    RETURN_HR_IF_NULL(attributes, E_POINTER);
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_sourceAttributes.CopyTo(attributes);
}

IFACEMETHODIMP VCamMediaSource::GetStreamAttributes(DWORD /*streamId*/, IMFAttributes** attributes)
{
    RETURN_HR_IF_NULL(attributes, E_POINTER);
    std::lock_guard<std::mutex> lk(m_lock);
    if (m_shutdown) return MF_E_SHUTDOWN;
    return m_streamAttributes.CopyTo(attributes);
}

IFACEMETHODIMP VCamMediaSource::SetD3DManager(IUnknown* /*manager*/)
{
    // Software source produces system-memory NV12; no D3D manager needed.
    return E_NOTIMPL;
}

// ---- IMFGetService ---------------------------------------------------------

IFACEMETHODIMP VCamMediaSource::GetService(REFGUID /*guidService*/, REFIID riid, LPVOID* ppv)
{
    RETURN_HR_IF_NULL(ppv, E_POINTER);
    *ppv = nullptr;
    // The source itself is the only service object we expose.
    if (riid == __uuidof(IMFMediaSourceEx) || riid == __uuidof(IMFMediaSource))
        return QueryInterface(riid, ppv);
    return MF_E_UNSUPPORTED_SERVICE;
}

// ---- IKsControl ------------------------------------------------------------
// No camera controls (brightness, PTZ, etc.) are supported; report "not found"
// so the Frame Server accepts the source and simply exposes no controls.

IFACEMETHODIMP VCamMediaSource::KsProperty(PKSPROPERTY, ULONG, LPVOID, ULONG, ULONG* bytesReturned)
{
    if (bytesReturned) *bytesReturned = 0;
    return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
}

IFACEMETHODIMP VCamMediaSource::KsMethod(PKSMETHOD, ULONG, LPVOID, ULONG, ULONG* bytesReturned)
{
    if (bytesReturned) *bytesReturned = 0;
    return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
}

IFACEMETHODIMP VCamMediaSource::KsEvent(PKSEVENT, ULONG, LPVOID, ULONG, ULONG* bytesReturned)
{
    if (bytesReturned) *bytesReturned = 0;
    return HRESULT_FROM_WIN32(ERROR_SET_NOT_FOUND);
}

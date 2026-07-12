#include "FrameSource.h"
#include <algorithm>
#include <cmath>
#include <cstring>

FrameSource& FrameSource::Instance() {
    static FrameSource s;
    return s;
}

void FrameSource::SetFormat(int32_t width, int32_t height, int32_t fps) {
    width_.store(width);
    height_.store(height);
    fps_.store(fps > 0 ? fps : 30);
    queue_.Configure(FrameQueue::Nv12Size(width, height), /*capacity*/ 4);
    lastTs_.store(0);
}

void FrameSource::PushNv12(const uint8_t* nv12, size_t length, int64_t ts100ns, int64_t dur100ns) {
    queue_.Push(nv12, length, ts100ns, dur100ns);
}

void FrameSource::Reset() {
    queue_.Clear();
    lastTs_.store(0);
}

void FrameSource::NextFrame(std::vector<uint8_t>& out, int64_t& ts100ns, int64_t& dur100ns) {
    const int32_t w = width_.load();
    const int32_t h = height_.load();
    const int32_t fps = fps_.load();
    const int64_t frameDur = 10'000'000LL / std::max(1, fps);

    FrameSlot slot;
    if (queue_.Pop(slot) && slot.data.size() == FrameQueue::Nv12Size(w, h)) {
        out = std::move(slot.data);
        // Ensure strictly increasing timestamps even if the producer's clock stalls.
        int64_t ts = std::max(slot.timestamp100ns, lastTs_.load() + frameDur);
        lastTs_.store(ts);
        ts100ns = ts;
        dur100ns = slot.duration100ns > 0 ? slot.duration100ns : frameDur;
        return;
    }

    // No queued frame -> animated standby.
    RenderStandby(out);
    int64_t ts = lastTs_.load() + frameDur;
    lastTs_.store(ts);
    ts100ns = ts;
    dur100ns = frameDur;
    standbyPhase_.fetch_add(1);
}

void FrameSource::RenderStandby(std::vector<uint8_t>& out) const {
    const int32_t w = std::max(2, width_.load());
    const int32_t h = std::max(2, height_.load());
    const size_t ySize = static_cast<size_t>(w) * h;
    out.assign(FrameQueue::Nv12Size(w, h), 0);

    // Dark vertical gradient with a moving highlight band (mirrors the managed
    // StandbyFrameGenerator) so consumers see a clearly-live image while waiting.
    const int band = static_cast<int>((standbyPhase_.load() * 4) % h);
    for (int y = 0; y < h; ++y) {
        int baseLuma = 18 + 24 * y / h;
        int dist = std::abs(y - band);
        int highlight = dist < 40 ? (40 - dist) : 0;
        uint8_t luma = static_cast<uint8_t>(std::min(235, baseLuma + highlight));
        std::memset(out.data() + static_cast<size_t>(y) * w, luma, w);
    }
    // Neutral chroma (128) => grayscale.
    std::memset(out.data() + ySize, 128, ySize / 2);
}

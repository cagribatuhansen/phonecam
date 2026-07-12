#pragma once
#include <cstdint>
#include <cstddef>
#include <mutex>
#include <vector>
#include <deque>

// Bounded, thread-safe NV12 frame ring shared between the C ABI producer
// (PhoneCam_VCam_SubmitFrame) and the Media Foundation media source consumer.
// Overwrites the oldest frame when full so the producer never blocks and the
// camera never freezes on a stale frame.
struct FrameSlot {
    std::vector<uint8_t> data;
    int64_t timestamp100ns = 0;
    int64_t duration100ns = 0;
};

class FrameQueue {
public:
    static constexpr size_t Nv12Size(int32_t w, int32_t h) {
        return static_cast<size_t>(w) * h + (static_cast<size_t>(w) * h / 2);
    }

    void Configure(size_t frameBytes, size_t capacity);
    void Push(const uint8_t* nv12, size_t length, int64_t ts, int64_t dur);
    bool Pop(FrameSlot& out);   // true if a frame was available
    void Clear();

private:
    std::mutex m_;
    std::deque<FrameSlot> q_;
    size_t frameBytes_ = 0;
    size_t capacity_ = 4;
};

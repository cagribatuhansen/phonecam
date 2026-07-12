#include "FrameQueue.h"
#include <algorithm>
#include <cstring>

void FrameQueue::Configure(size_t frameBytes, size_t capacity) {
    std::lock_guard<std::mutex> lk(m_);
    frameBytes_ = frameBytes;
    capacity_ = std::max<size_t>(2, capacity);
    q_.clear();
}

void FrameQueue::Push(const uint8_t* nv12, size_t length, int64_t ts, int64_t dur) {
    std::lock_guard<std::mutex> lk(m_);
    if (length != frameBytes_) return;      // wrong-sized frame: ignore defensively
    while (q_.size() >= capacity_) q_.pop_front();   // drop oldest, never block
    FrameSlot slot;
    slot.data.assign(nv12, nv12 + length);
    slot.timestamp100ns = ts;
    slot.duration100ns = dur;
    q_.push_back(std::move(slot));
}

bool FrameQueue::Pop(FrameSlot& out) {
    std::lock_guard<std::mutex> lk(m_);
    if (q_.empty()) return false;
    out = std::move(q_.front());
    q_.pop_front();
    return true;
}

void FrameQueue::Clear() {
    std::lock_guard<std::mutex> lk(m_);
    q_.clear();
}

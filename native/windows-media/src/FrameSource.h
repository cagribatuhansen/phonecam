#pragma once
#include "FrameQueue.h"
#include <atomic>
#include <cstdint>
#include <mutex>
#include <vector>

// Process-wide bridge between the C ABI producer (PhoneCam_VCam_SubmitFrame) and
// the Media Foundation stream consumer (VCamStream). Holds the active format, the
// NV12 frame queue and a standby-frame generator so the camera always has a valid
// frame to emit — a real one when the phone is streaming, an animated standby frame
// otherwise (never a frozen last frame, never a crash).
class FrameSource {
public:
    static FrameSource& Instance();

    // Called by the C ABI when the camera starts and when a frame arrives.
    void SetFormat(int32_t width, int32_t height, int32_t fps);
    void PushNv12(const uint8_t* nv12, size_t length, int64_t ts100ns, int64_t dur100ns);
    void Reset();

    int32_t Width()  const { return width_; }
    int32_t Height() const { return height_; }
    int32_t Fps()    const { return fps_; }

    // Fills 'out' with the next NV12 frame to present. Returns a real queued frame
    // if available; otherwise renders an animated standby frame. Always succeeds
    // once a format is set.
    void NextFrame(std::vector<uint8_t>& out, int64_t& ts100ns, int64_t& dur100ns);

private:
    FrameSource() = default;
    void RenderStandby(std::vector<uint8_t>& out) const;

    std::atomic<int32_t> width_{0};
    std::atomic<int32_t> height_{0};
    std::atomic<int32_t> fps_{30};
    FrameQueue queue_;
    std::atomic<uint64_t> standbyPhase_{0};
    std::atomic<int64_t> lastTs_{0};
};

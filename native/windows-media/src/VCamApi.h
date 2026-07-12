#pragma once
#include <cstdint>

// C ABI for the PhoneCam Media Foundation virtual camera. These exports are the
// contract P/Invoked by apps/windows/PhoneCam.VirtualCamera/NativeVirtualCamera.cs.
// All frame data is NV12. Return 0 = S_OK, 1 = camera busy/in use, other = error.

extern "C" {

// Creates and registers "PhoneCam Virtual Camera" (Windows 11:
// MFCreateVirtualCamera; Windows 10: DirectShow source filter) at the given format.
__declspec(dllexport) int32_t PhoneCam_VCam_Start(int32_t width, int32_t height, int32_t fps);

// Queues one NV12 frame for delivery to consumers. timestamp/duration are 100-ns.
// Non-blocking: drops the oldest frame if the consumer is behind (never stalls).
__declspec(dllexport) int32_t PhoneCam_VCam_SubmitFrame(
    const uint8_t* nv12, int32_t length, int64_t timestamp100ns, int64_t duration100ns);

// Stops and unregisters the camera. Safe to call when not started.
__declspec(dllexport) int32_t PhoneCam_VCam_Stop();

} // extern "C"

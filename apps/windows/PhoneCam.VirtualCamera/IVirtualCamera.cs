namespace PhoneCam.VirtualCamera;

public enum VirtualCameraState { Stopped, Starting, Running, InUseElsewhere, Error }

/// <summary>
/// Managed contract over the native Media Foundation virtual camera. The concrete
/// implementation (<see cref="NativeVirtualCamera"/>) P/Invokes PhoneCamVCam.dll;
/// see docs/WINDOWS_VIRTUAL_CAMERA.md. This interface keeps the media pipeline and
/// UI testable without the native binary.
/// </summary>
public interface IVirtualCamera : IDisposable
{
    VirtualCameraState State { get; }
    string DeviceName { get; }

    /// <summary>Registers/activates the camera at the given format.</summary>
    void Start(int width, int height, int fps);

    /// <summary>Pushes one NV12 frame to consumers. No-op if not running.</summary>
    void SubmitFrame(VideoFrame frame);

    void Stop();
}

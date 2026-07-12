using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace PhoneCam.VirtualCamera;

/// <summary>
/// P/Invoke bridge to the native Media Foundation virtual camera (PhoneCamVCam.dll,
/// built from native/windows-media — see docs/WINDOWS_VIRTUAL_CAMERA.md). The DLL is
/// only present after the native build; when absent, <see cref="IsAvailable"/> is
/// false and callers fall back gracefully. All frame data is NV12.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class NativeVirtualCamera : IVirtualCamera
{
    private const string Dll = "PhoneCamVCam";

    // C ABI exported by the native DLL.
    [DllImport(Dll, EntryPoint = "PhoneCam_VCam_Start", CallingConvention = CallingConvention.Cdecl)]
    private static extern int NativeStart(int width, int height, int fps);

    [DllImport(Dll, EntryPoint = "PhoneCam_VCam_SubmitFrame", CallingConvention = CallingConvention.Cdecl)]
    private static extern int NativeSubmit(byte[] nv12, int length, long timestamp100Ns, long duration100Ns);

    [DllImport(Dll, EntryPoint = "PhoneCam_VCam_Stop", CallingConvention = CallingConvention.Cdecl)]
    private static extern int NativeStop();

    private FrameClock? _clock;
    private readonly long _startTicks = Environment.TickCount64;

    public VirtualCameraState State { get; private set; } = VirtualCameraState.Stopped;
    public string DeviceName => "PhoneCam Virtual Camera";

    /// <summary>True only if the native DLL can be loaded (i.e. it was built/installed).</summary>
    public static bool IsAvailable
    {
        get
        {
            try { return NativeLibrary.TryLoad(Dll, out _); }
            catch { return false; }
        }
    }

    public void Start(int width, int height, int fps)
    {
        State = VirtualCameraState.Starting;
        int hr = NativeStart(width, height, fps);
        if (hr != 0)
        {
            State = hr == 1 ? VirtualCameraState.InUseElsewhere : VirtualCameraState.Error;
            throw new InvalidOperationException($"Virtual camera start failed (hr={hr}).");
        }
        _clock = new FrameClock(fps);
        State = VirtualCameraState.Running;
    }

    public void SubmitFrame(VideoFrame frame)
    {
        if (State != VirtualCameraState.Running || _clock is null) return;
        long elapsed = (Environment.TickCount64 - _startTicks) * 10_000; // ms -> 100ns
        long ts = _clock.NextTimestamp(elapsed);
        _ = NativeSubmit(frame.Data, frame.Data.Length, ts, _clock.FrameDuration);
    }

    public void Stop()
    {
        if (State == VirtualCameraState.Stopped) return;
        try { NativeStop(); } catch (DllNotFoundException) { }
        State = VirtualCameraState.Stopped;
    }

    public void Dispose() => Stop();
}

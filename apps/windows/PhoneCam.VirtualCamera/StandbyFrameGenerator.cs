namespace PhoneCam.VirtualCamera;

/// <summary>
/// Produces the NV12 "waiting for phone" frame the virtual camera emits when no
/// stream is connected, so consuming apps see a defined image (never a frozen last
/// frame, never a crash). A subtle animated gradient proves the pipeline is live.
/// </summary>
public sealed class StandbyFrameGenerator
{
    private readonly int _width;
    private readonly int _height;

    public StandbyFrameGenerator(int width = 1280, int height = 720)
    {
        if ((width & 1) != 0 || (height & 1) != 0)
            throw new ArgumentException("Dimensions must be even for NV12.");
        _width = width;
        _height = height;
    }

    /// <summary>
    /// Renders a standby NV12 frame. <paramref name="phase"/> (0..1) animates a
    /// gentle brightness sweep so the image is clearly live, not stuck.
    /// </summary>
    public byte[] Render(double phase)
    {
        var nv12 = new byte[Nv12.BufferSize(_width, _height)];
        int uvStart = Nv12.UvPlaneOffset(_width, _height);

        // Dark background with a soft vertical gradient + moving highlight band.
        int band = (int)((phase % 1.0) * _height);
        for (int y = 0; y < _height; y++)
        {
            int baseLuma = 18 + 24 * y / _height;
            int dist = Math.Abs(y - band);
            int highlight = dist < 40 ? (40 - dist) : 0;
            byte luma = (byte)Math.Min(235, baseLuma + highlight);
            int row = y * _width;
            for (int x = 0; x < _width; x++)
                nv12[row + x] = luma;
        }

        // Neutral chroma (128,128) = grayscale.
        for (int i = uvStart; i < nv12.Length; i++)
            nv12[i] = 128;

        return nv12;
    }

    public int Width => _width;
    public int Height => _height;
}

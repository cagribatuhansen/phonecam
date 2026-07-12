namespace PhoneCam.VirtualCamera;

/// <summary>
/// NV12 helpers. NV12 = full-res Y plane followed by an interleaved half-res UV
/// plane; both dimensions must be even. Used to feed the Media Foundation virtual
/// camera, whose consumers commonly expect NV12. Conversion uses BT.601 (SD) which
/// matches typical webcam expectations.
/// </summary>
public static class Nv12
{
    /// <summary>Bytes required for an NV12 frame of the given even dimensions.</summary>
    public static int BufferSize(int width, int height)
    {
        EnsureEven(width, height);
        return width * height + (width * height / 2);
    }

    /// <summary>Offset where the interleaved UV plane starts.</summary>
    public static int UvPlaneOffset(int width, int height) => width * height;

    /// <summary>Converts a tightly packed RGBA32 buffer to NV12 (BT.601, limited range).</summary>
    public static byte[] FromRgba32(ReadOnlySpan<byte> rgba, int width, int height)
    {
        EnsureEven(width, height);
        if (rgba.Length < width * height * 4)
            throw new ArgumentException("RGBA buffer too small.", nameof(rgba));

        var nv12 = new byte[BufferSize(width, height)];
        int uvStart = UvPlaneOffset(width, height);

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                byte r = rgba[i], g = rgba[i + 1], b = rgba[i + 2];

                // BT.601 limited-range Y'CbCr.
                int yy = (66 * r + 129 * g + 25 * b + 128 >> 8) + 16;
                nv12[y * width + x] = Clamp(yy);

                // Subsample UV at even coordinates.
                if ((x & 1) == 0 && (y & 1) == 0)
                {
                    int u = (-38 * r - 74 * g + 112 * b + 128 >> 8) + 128;
                    int v = (112 * r - 94 * g - 18 * b + 128 >> 8) + 128;
                    int uvIndex = uvStart + (y / 2) * width + (x / 2) * 2;
                    nv12[uvIndex] = Clamp(u);
                    nv12[uvIndex + 1] = Clamp(v);
                }
            }
        }
        return nv12;
    }

    /// <summary>
    /// Converts a planar I420 (YUV420p: full Y, then U, then V planes) buffer to
    /// NV12 (Y plane, then interleaved UV). Pure repacking, no color math. This is
    /// the format the WebRTC VP8 decoder produces, fed to the virtual camera.
    /// </summary>
    public static byte[] FromI420(ReadOnlySpan<byte> i420, int width, int height)
    {
        EnsureEven(width, height);
        int ySize = width * height;
        int chromaSize = ySize / 4;               // each of U, V is (w/2 * h/2)
        if (i420.Length < ySize + 2 * chromaSize)
            throw new ArgumentException("I420 buffer too small.", nameof(i420));

        var nv12 = new byte[BufferSize(width, height)];
        // Y plane copies verbatim.
        i420.Slice(0, ySize).CopyTo(nv12);

        ReadOnlySpan<byte> u = i420.Slice(ySize, chromaSize);
        ReadOnlySpan<byte> v = i420.Slice(ySize + chromaSize, chromaSize);
        int uvStart = ySize;
        for (int i = 0; i < chromaSize; i++)
        {
            nv12[uvStart + i * 2] = u[i];
            nv12[uvStart + i * 2 + 1] = v[i];
        }
        return nv12;
    }

    /// <summary>
    /// Computes the letterbox destination rectangle to fit a source of size
    /// (sw,sh) inside a target (tw,th) preserving aspect ratio.
    /// </summary>
    public static (int X, int Y, int W, int H) LetterboxRect(int sw, int sh, int tw, int th)
    {
        double scale = Math.Min((double)tw / sw, (double)th / sh);
        int w = (int)Math.Round(sw * scale);
        int h = (int)Math.Round(sh * scale);
        return ((tw - w) / 2, (th - h) / 2, w, h);
    }

    private static byte Clamp(int v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : v);

    private static void EnsureEven(int width, int height)
    {
        if (width <= 0 || height <= 0 || (width & 1) != 0 || (height & 1) != 0)
            throw new ArgumentException($"NV12 requires positive even dimensions, got {width}x{height}.");
    }
}

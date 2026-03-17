using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Canny-style edge detection — maps every crack, seam, and bolt.
/// Uses Gaussian blur + Sobel gradient + non-maximum suppression + hysteresis thresholding.
/// Parameters: "lowThreshold" (int, 50), "highThreshold" (int, 150)
/// </summary>
public sealed class CannyEdgeFilter : IImageFilter
{
    public string Name => "CannyEdge";
    public string Category => "Forensic";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int lowT = GetInt(parameters, "lowThreshold", 50);
        int highT = GetInt(parameters, "highThreshold", 150);
        var info = source.Info;
        int w = info.Width, h = info.Height;
        int bpp = info.BytesPerPixel;

        // Step 1: Convert to grayscale luminance
        float[] lum = new float[w * h];
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            for (int i = 0; i < w * h; i++)
            {
                int off = i * bpp;
                lum[i] = 0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2];
            }
        }

        // Step 2: Gaussian blur (3x3)
        float[] blurred = GaussianBlur3x3(lum, w, h);

        // Step 3: Sobel gradients
        float[] gradMag = new float[w * h];
        float[] gradDir = new float[w * h];
        for (int y = 1; y < h - 1; y++)
        {
            for (int x = 1; x < w - 1; x++)
            {
                float gx = -blurred[(y - 1) * w + x - 1] + blurred[(y - 1) * w + x + 1]
                          - 2 * blurred[y * w + x - 1] + 2 * blurred[y * w + x + 1]
                          - blurred[(y + 1) * w + x - 1] + blurred[(y + 1) * w + x + 1];
                float gy = -blurred[(y - 1) * w + x - 1] - 2 * blurred[(y - 1) * w + x] - blurred[(y - 1) * w + x + 1]
                          + blurred[(y + 1) * w + x - 1] + 2 * blurred[(y + 1) * w + x] + blurred[(y + 1) * w + x + 1];

                gradMag[y * w + x] = MathF.Sqrt(gx * gx + gy * gy);
                gradDir[y * w + x] = MathF.Atan2(gy, gx);
            }
        }

        // Step 4: Non-maximum suppression
        float[] nms = new float[w * h];
        for (int y = 1; y < h - 1; y++)
        {
            for (int x = 1; x < w - 1; x++)
            {
                float angle = gradDir[y * w + x] * 180f / MathF.PI;
                if (angle < 0) angle += 180f;

                float q, r;
                if (angle < 22.5f || angle >= 157.5f) { q = gradMag[y * w + x + 1]; r = gradMag[y * w + x - 1]; }
                else if (angle < 67.5f) { q = gradMag[(y + 1) * w + x + 1]; r = gradMag[(y - 1) * w + x - 1]; }
                else if (angle < 112.5f) { q = gradMag[(y + 1) * w + x]; r = gradMag[(y - 1) * w + x]; }
                else { q = gradMag[(y - 1) * w + x + 1]; r = gradMag[(y + 1) * w + x - 1]; }

                nms[y * w + x] = (gradMag[y * w + x] >= q && gradMag[y * w + x] >= r) ? gradMag[y * w + x] : 0;
            }
        }

        // Step 5: Hysteresis thresholding
        byte[] edge = new byte[w * h];
        for (int y = 1; y < h - 1; y++)
        {
            for (int x = 1; x < w - 1; x++)
            {
                float val = nms[y * w + x];
                if (val >= highT) edge[y * w + x] = 255;
                else if (val >= lowT)
                {
                    // Check 8-neighbors for strong edge
                    bool hasStrong = false;
                    for (int dy = -1; dy <= 1 && !hasStrong; dy++)
                        for (int dx = -1; dx <= 1 && !hasStrong; dx++)
                            if (nms[(y + dy) * w + x + dx] >= highT) hasStrong = true;
                    edge[y * w + x] = hasStrong ? (byte)255 : (byte)0;
                }
            }
        }

        // Write result
        var result = new SKBitmap(info);
        unsafe
        {
            var dstPtr = (byte*)result.GetPixels().ToPointer();
            for (int i = 0; i < w * h; i++)
            {
                int off = i * bpp;
                dstPtr[off] = edge[i];
                dstPtr[off + 1] = edge[i];
                dstPtr[off + 2] = edge[i];
                if (bpp > 3) dstPtr[off + 3] = 255;
            }
        }
        return result;
    }

    private static float[] GaussianBlur3x3(float[] src, int w, int h)
    {
        float[] dst = new float[w * h];
        float[] k = [1, 2, 1, 2, 4, 2, 1, 2, 1];
        for (int y = 1; y < h - 1; y++)
        {
            for (int x = 1; x < w - 1; x++)
            {
                float sum = 0;
                int ki = 0;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        sum += src[(y + dy) * w + x + dx] * k[ki++];
                dst[y * w + x] = sum / 16f;
            }
        }
        return dst;
    }

    private static int GetInt(Dictionary<string, object>? p, string key, int def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { int i => i, float f => (int)f, double d => (int)d, string s when int.TryParse(s, out var pi) => pi, _ => def };
    }
}

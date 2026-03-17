using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Ridge detection — specialized for finding thin, hair-line fractures
/// in high-stress components like turbine blades.
/// Uses Hessian matrix eigenvalues to detect ridge-like structures.
/// Parameter: "sensitivity" (float, default 0.5)
/// </summary>
public sealed class RidgeDetectionFilter : IImageFilter
{
    public string Name => "RidgeDetect";
    public string Category => "Forensic";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float sensitivity = GetFloat(parameters, "sensitivity", 0.5f);
        var info = source.Info;
        int w = info.Width, h = info.Height, bpp = info.BytesPerPixel;

        // Convert to grayscale
        float[] gray = new float[w * h];
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            for (int i = 0; i < w * h; i++)
            {
                int off = i * bpp;
                gray[i] = 0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2];
            }
        }

        // Gaussian blur to reduce noise
        float[] blurred = GaussianBlur5x5(gray, w, h);

        // Compute Hessian matrix components and ridge strength
        float[] ridge = new float[w * h];
        float maxRidge = 0;

        for (int y = 2; y < h - 2; y++)
        {
            for (int x = 2; x < w - 2; x++)
            {
                // Second derivatives
                float dxx = blurred[y * w + x + 1] - 2 * blurred[y * w + x] + blurred[y * w + x - 1];
                float dyy = blurred[(y + 1) * w + x] - 2 * blurred[y * w + x] + blurred[(y - 1) * w + x];
                float dxy = (blurred[(y + 1) * w + x + 1] - blurred[(y + 1) * w + x - 1]
                           - blurred[(y - 1) * w + x + 1] + blurred[(y - 1) * w + x - 1]) / 4f;

                // Eigenvalues of Hessian: detect ridge-like structures
                float trace = dxx + dyy;
                float det = dxx * dyy - dxy * dxy;
                float disc = MathF.Sqrt(MathF.Max(trace * trace / 4f - det, 0));
                float lambda1 = trace / 2f + disc;
                float lambda2 = trace / 2f - disc;

                // Ridge: one eigenvalue large (perpendicular to ridge), one small
                float ridgeStrength = MathF.Max(MathF.Abs(lambda1), MathF.Abs(lambda2));
                ridge[y * w + x] = ridgeStrength;
                if (ridgeStrength > maxRidge) maxRidge = ridgeStrength;
            }
        }

        // Normalize and threshold
        float thresh = maxRidge * (1f - sensitivity) * 0.3f;
        var result = new SKBitmap(info);
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < w * h; i++)
            {
                int off = i * bpp;
                if (ridge[i] > thresh && maxRidge > 0)
                {
                    float norm = Math.Clamp(ridge[i] / maxRidge, 0, 1);
                    // Cyan highlight for ridges on darkened background
                    dstPtr[off] = 0;
                    dstPtr[off + 1] = (byte)(norm * 255);
                    dstPtr[off + 2] = (byte)(norm * 255);
                }
                else
                {
                    byte g = (byte)(0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2]);
                    dstPtr[off] = (byte)(g / 3);
                    dstPtr[off + 1] = (byte)(g / 3);
                    dstPtr[off + 2] = (byte)(g / 3);
                }
                if (bpp > 3) dstPtr[off + 3] = 255;
            }
        }
        return result;
    }

    private static float[] GaussianBlur5x5(float[] src, int w, int h)
    {
        float[] dst = new float[w * h];
        float[] k = [1, 4, 6, 4, 1, 4, 16, 24, 16, 4, 6, 24, 36, 24, 6, 4, 16, 24, 16, 4, 1, 4, 6, 4, 1];
        for (int y = 2; y < h - 2; y++)
        {
            for (int x = 2; x < w - 2; x++)
            {
                float sum = 0; int ki = 0;
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        sum += src[(y + dy) * w + x + dx] * k[ki++];
                dst[y * w + x] = sum / 256f;
            }
        }
        return dst;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

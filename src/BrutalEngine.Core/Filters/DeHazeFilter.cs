using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// De-Haze / Smoke Removal — uses dark channel prior algorithm 
/// to clear up images taken in dusty or steam-filled factory floors.
/// Parameter: "strength" (float, default 0.7)
/// </summary>
public sealed class DeHazeFilter : IImageFilter
{
    public string Name => "DeHaze";
    public string Category => "Visibility";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float strength = GetFloat(parameters, "strength", 0.7f);
        var info = source.Info;
        int w = info.Width, h = info.Height, bpp = info.BytesPerPixel;
        int patchSize = 15;

        // Step 1: Compute dark channel (min of RGB in local patch)
        float[] darkChannel = new float[w * h];
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float minVal = 255;
                    int y0 = Math.Max(0, y - patchSize / 2);
                    int y1 = Math.Min(h - 1, y + patchSize / 2);
                    int x0 = Math.Max(0, x - patchSize / 2);
                    int x1 = Math.Min(w - 1, x + patchSize / 2);

                    for (int py = y0; py <= y1; py++)
                    {
                        for (int px = x0; px <= x1; px++)
                        {
                            int off = (py * w + px) * bpp;
                            float minRgb = Math.Min(srcPtr[off], Math.Min(srcPtr[off + 1], srcPtr[off + 2]));
                            minVal = Math.Min(minVal, minRgb);
                        }
                    }
                    darkChannel[y * w + x] = minVal;
                }
            }
        }

        // Step 2: Estimate atmospheric light (top 0.1% brightest in dark channel)
        float[] sorted = (float[])darkChannel.Clone();
        Array.Sort(sorted);
        float threshold = sorted[(int)(sorted.Length * 0.999)];

        float aR = 0, aG = 0, aB = 0;
        int aCount = 0;
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            for (int i = 0; i < w * h; i++)
            {
                if (darkChannel[i] >= threshold)
                {
                    int off = i * bpp;
                    aR += srcPtr[off]; aG += srcPtr[off + 1]; aB += srcPtr[off + 2];
                    aCount++;
                }
            }
        }
        aCount = Math.Max(aCount, 1);
        aR /= aCount; aG /= aCount; aB /= aCount;
        float aMax = Math.Max(aR, Math.Max(aG, aB));
        if (aMax < 1) aMax = 255;

        // Step 3: Compute transmission and recover scene
        var result = new SKBitmap(info);
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < w * h; i++)
            {
                int off = i * bpp;
                float t = 1.0f - strength * (darkChannel[i] / aMax);
                t = Math.Max(t, 0.1f); // Prevent division by very small numbers

                dstPtr[off] = (byte)Math.Clamp((int)((srcPtr[off] - aR * (1 - t)) / t), 0, 255);
                dstPtr[off + 1] = (byte)Math.Clamp((int)((srcPtr[off + 1] - aG * (1 - t)) / t), 0, 255);
                dstPtr[off + 2] = (byte)Math.Clamp((int)((srcPtr[off + 2] - aB * (1 - t)) / t), 0, 255);
                if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
            }
        }
        return result;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

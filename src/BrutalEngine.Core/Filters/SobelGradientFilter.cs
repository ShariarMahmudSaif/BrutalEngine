using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Sobel gradient magnitude — highlights surface texture changes.
/// Perfect for spotting pitting or corrosion on metal plates.
/// Parameter: "scale" (float, default 1.0)
/// </summary>
public sealed class SobelGradientFilter : IImageFilter
{
    public string Name => "SobelGradient";
    public string Category => "Forensic";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float scale = GetFloat(parameters, "scale", 1.0f);
        var info = source.Info;
        int w = info.Width, h = info.Height, bpp = info.BytesPerPixel;
        var result = new SKBitmap(info);

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    float Lum(int px, int py)
                    {
                        int off = (py * w + px) * bpp;
                        return 0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2];
                    }

                    float gx = -Lum(x - 1, y - 1) + Lum(x + 1, y - 1)
                              - 2 * Lum(x - 1, y) + 2 * Lum(x + 1, y)
                              - Lum(x - 1, y + 1) + Lum(x + 1, y + 1);
                    float gy = -Lum(x - 1, y - 1) - 2 * Lum(x, y - 1) - Lum(x + 1, y - 1)
                              + Lum(x - 1, y + 1) + 2 * Lum(x, y + 1) + Lum(x + 1, y + 1);

                    float mag = MathF.Sqrt(gx * gx + gy * gy) * scale;
                    byte v = (byte)Math.Clamp((int)mag, 0, 255);

                    // Color-map: low=blue, mid=green, high=red
                    byte r, g, b;
                    if (mag < 85) { r = 0; g = (byte)(v * 2); b = (byte)(200 - v); }
                    else if (mag < 170) { r = (byte)(v); g = (byte)(255 - v); b = 0; }
                    else { r = 255; g = (byte)(255 - v); b = 0; }

                    int dOff = (y * w + x) * bpp;
                    dstPtr[dOff] = r;
                    dstPtr[dOff + 1] = g;
                    dstPtr[dOff + 2] = b;
                    if (bpp > 3) dstPtr[dOff + 3] = 255;
                }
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

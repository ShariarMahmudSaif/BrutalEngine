using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// HSL Adjustment — Photoshop-style Hue/Saturation/Lightness control.
/// Parameters: "hueShift" (float, 0, -180..180), "saturation" (float, 1.0), "lightness" (float, 0, -100..100)
/// </summary>
public sealed class HslAdjustFilter : IImageFilter
{
    public string Name => "HSLAdjust";
    public string Category => "Adjust";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float hueShift = GetFloat(parameters, "hueShift", 0f);
        float satMult = GetFloat(parameters, "saturation", 1.0f);
        float lightAdj = GetFloat(parameters, "lightness", 0f) / 100f;

        var info = source.Info;
        int bpp = info.BytesPerPixel;
        int total = info.Width * info.Height;
        var result = new SKBitmap(info);

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < total; i++)
            {
                int off = i * bpp;
                float r = srcPtr[off] / 255f, g = srcPtr[off + 1] / 255f, b = srcPtr[off + 2] / 255f;

                var (h, s, l) = RgbToHsl(r, g, b);
                h = (h + hueShift / 360f) % 1f;
                if (h < 0) h += 1f;
                s = Math.Clamp(s * satMult, 0, 1);
                l = Math.Clamp(l + lightAdj, 0, 1);
                var (nr, ng, nb) = HslToRgb(h, s, l);

                dstPtr[off] = (byte)(nr * 255);
                dstPtr[off + 1] = (byte)(ng * 255);
                dstPtr[off + 2] = (byte)(nb * 255);
                if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
            }
        }
        return result;
    }

    private static (float h, float s, float l) RgbToHsl(float r, float g, float b)
    {
        float max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        float l = (max + min) / 2f, h = 0, s = 0;
        if (max != min)
        {
            float d = max - min;
            s = l > 0.5f ? d / (2f - max - min) : d / (max + min);
            if (max == r) h = ((g - b) / d + (g < b ? 6 : 0)) / 6f;
            else if (max == g) h = ((b - r) / d + 2) / 6f;
            else h = ((r - g) / d + 4) / 6f;
        }
        return (h, s, l);
    }

    private static (float r, float g, float b) HslToRgb(float h, float s, float l)
    {
        if (s == 0) return (l, l, l);
        float q = l < 0.5f ? l * (1 + s) : l + s - l * s;
        float p = 2 * l - q;
        return (HueToRgb(p, q, h + 1 / 3f), HueToRgb(p, q, h), HueToRgb(p, q, h - 1 / 3f));
    }

    private static float HueToRgb(float p, float q, float t)
    {
        if (t < 0) t += 1; if (t > 1) t -= 1;
        if (t < 1 / 6f) return p + (q - p) * 6 * t;
        if (t < 1 / 2f) return q;
        if (t < 2 / 3f) return p + (q - p) * (2 / 3f - t) * 6;
        return p;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Gamma Correction — manual override to lift mid-tones in deep engine bays.
/// Parameter: "gamma" (float, default 1.5 = brighten; 0.5 = darken)
/// </summary>
public sealed class GammaCorrectionFilter : IImageFilter
{
    public string Name => "GammaCorrection";
    public string Category => "Visibility";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float gamma = GetFloat(parameters, "gamma", 1.5f);
        float invGamma = 1.0f / Math.Max(gamma, 0.01f);

        // Build LUT for fast pixel mapping
        byte[] lut = new byte[256];
        for (int i = 0; i < 256; i++)
            lut[i] = (byte)Math.Clamp((int)(255f * MathF.Pow(i / 255f, invGamma)), 0, 255);

        var info = source.Info;
        var result = new SKBitmap(info);
        int bpp = info.BytesPerPixel;
        int total = info.Width * info.Height;

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < total; i++)
            {
                int off = i * bpp;
                dstPtr[off] = lut[srcPtr[off]];
                dstPtr[off + 1] = lut[srcPtr[off + 1]];
                dstPtr[off + 2] = lut[srcPtr[off + 2]];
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

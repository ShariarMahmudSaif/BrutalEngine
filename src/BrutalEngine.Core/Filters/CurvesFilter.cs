using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Curves filter — Simple S-curve (contrast boost), inverse S-curve (flat), or linear.
/// Parameters: "mode" (string: "S"|"InverseS"|"Linear", default "S"), "strength" (float 0..1, default 0.5)
/// </summary>
public sealed class CurvesFilter : IImageFilter
{
    public string Name => "Curves";
    public string Category => "Adjust";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        string mode = GetStr(parameters, "mode", "S");
        float strength = GetFloat(parameters, "strength", 0.5f);

        // Build LUT based on curve mode
        byte[] lut = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            float t = i / 255f;
            float curved = mode switch
            {
                "InverseS" => InverseSCurve(t, strength),
                "Linear" => t,
                _ => SCurve(t, strength) // default S-curve
            };
            lut[i] = (byte)(Math.Clamp(curved, 0, 1) * 255);
        }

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
                dstPtr[off] = lut[srcPtr[off]];
                dstPtr[off + 1] = lut[srcPtr[off + 1]];
                dstPtr[off + 2] = lut[srcPtr[off + 2]];
                if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
            }
        }
        return result;
    }

    private static float SCurve(float t, float s)
    {
        // Parametric S-curve: blend between linear and sigmoid
        float sigmoid = 1f / (1f + MathF.Exp(-((t - 0.5f) * 12f * s)));
        return t * (1f - s) + sigmoid * s;
    }

    private static float InverseSCurve(float t, float s)
    {
        // Inverse S — flatten midtones, expand shadows/highlights
        float flat = 0.5f + (t - 0.5f) * (1f - s * 0.8f);
        return t * (1f - s) + flat * s;
    }

    private static string GetStr(Dictionary<string, object>? p, string key, string def) =>
        p is not null && p.TryGetValue(key, out var val) && val is string s ? s : def;

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

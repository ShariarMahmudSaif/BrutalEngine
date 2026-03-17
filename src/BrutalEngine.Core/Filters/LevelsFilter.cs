using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Levels Adjustment — Photoshop-style black-point / white-point / midtone gamma.
/// Parameters: "black" (int, 0, 0..255), "white" (int, 255, 0..255), "gamma" (float, 1.0, 0.01..9.99)
/// </summary>
public sealed class LevelsFilter : IImageFilter
{
    public string Name => "Levels";
    public string Category => "Adjust";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int black = GetInt(parameters, "black", 0);
        int white = GetInt(parameters, "white", 255);
        float gamma = GetFloat(parameters, "gamma", 1.0f);
        if (white <= black) white = black + 1;

        // Build LUT
        byte[] lut = new byte[256];
        float range = white - black;
        for (int i = 0; i < 256; i++)
        {
            float norm = Math.Clamp((i - black) / range, 0, 1);
            float corrected = MathF.Pow(norm, 1f / gamma);
            lut[i] = (byte)(corrected * 255);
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

    private static int GetInt(Dictionary<string, object>? p, string key, int def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { int i => i, float f => (int)f, double d => (int)d, string s when int.TryParse(s, out var pi) => pi, _ => def };
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

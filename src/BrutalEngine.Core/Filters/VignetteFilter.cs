using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Vignette effect — darkened edges, industrial look.
/// Parameters: "strength" (float, 0.6, 0..1), "radius" (float, 0.8, 0..2)
/// </summary>
public sealed class VignetteFilter : IImageFilter
{
    public string Name => "Vignette";
    public string Category => "Adjust";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float strength = GetFloat(parameters, "strength", 0.6f);
        float radius = GetFloat(parameters, "radius", 0.8f);

        int w = source.Width, h = source.Height;
        float cx = w / 2f, cy = h / 2f;
        float maxDist = MathF.Sqrt(cx * cx + cy * cy);

        var info = source.Info;
        int bpp = info.BytesPerPixel;
        var result = new SKBitmap(info);

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int off = (y * w + x) * bpp;
                    float dx = x - cx, dy = y - cy;
                    float dist = MathF.Sqrt(dx * dx + dy * dy) / maxDist;
                    float factor = 1f - strength * Math.Clamp((dist - radius) / (1f - radius), 0, 1);
                    factor = Math.Clamp(factor * factor, 0, 1); // smooth falloff

                    dstPtr[off] = (byte)(srcPtr[off] * factor);
                    dstPtr[off + 1] = (byte)(srcPtr[off + 1] * factor);
                    dstPtr[off + 2] = (byte)(srcPtr[off + 2] * factor);
                    if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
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

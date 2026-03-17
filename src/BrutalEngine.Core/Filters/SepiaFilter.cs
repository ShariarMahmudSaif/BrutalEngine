using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Sepia tone — warm vintage toning effect.
/// Parameters: "intensity" (float, 1.0, 0..1)
/// </summary>
public sealed class SepiaFilter : IImageFilter
{
    public string Name => "Sepia";
    public string Category => "Adjust";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float intensity = GetFloat(parameters, "intensity", 1.0f);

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
                float r = srcPtr[off], g = srcPtr[off + 1], b = srcPtr[off + 2];

                // Sepia matrix
                float sr = Math.Min(255, r * 0.393f + g * 0.769f + b * 0.189f);
                float sg = Math.Min(255, r * 0.349f + g * 0.686f + b * 0.168f);
                float sb = Math.Min(255, r * 0.272f + g * 0.534f + b * 0.131f);

                // Blend with original by intensity
                dstPtr[off] = (byte)(r + (sr - r) * intensity);
                dstPtr[off + 1] = (byte)(g + (sg - g) * intensity);
                dstPtr[off + 2] = (byte)(b + (sb - b) * intensity);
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

using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Posterize — reduce color depth for industrial / pop-art look.
/// Parameters: "levels" (int, 4, 2..32)
/// </summary>
public sealed class PosterizeFilter : IImageFilter
{
    public string Name => "Posterize";
    public string Category => "Adjust";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int levels = Math.Clamp(GetInt(parameters, "levels", 4), 2, 32);

        var info = source.Info;
        int bpp = info.BytesPerPixel;
        int total = info.Width * info.Height;
        var result = new SKBitmap(info);

        // Build LUT for quantization
        byte[] lut = new byte[256];
        float step = 255f / (levels - 1);
        for (int i = 0; i < 256; i++)
        {
            int q = (int)Math.Round(i / step);
            lut[i] = (byte)Math.Clamp(q * step, 0, 255);
        }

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
}

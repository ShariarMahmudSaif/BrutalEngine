using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Sobel edge detection filter for industrial crack/defect visual enhancement.
/// Parameter: "threshold" (int, default 30)
/// </summary>
public sealed class EdgeDetectFilter : IImageFilter
{
    public string Name => "EdgeDetect";
    public string Category => "Forensic";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int threshold = GetInt(parameters, "threshold", 30);
        var info = source.Info;
        int w = info.Width, h = info.Height;
        var result = new SKBitmap(info);

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();
            int bpp = info.BytesPerPixel;
            int stride = w * bpp;

            // Clear to black
            for (int i = 0; i < w * h * bpp; i++) dstPtr[i] = 0;

            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    // Sobel on luminance
                    int Lum(int px, int py)
                    {
                        int off = (py * w + px) * bpp;
                        return (int)(0.299 * srcPtr[off] + 0.587 * srcPtr[off + 1] + 0.114 * srcPtr[off + 2]);
                    }

                    int gx = -Lum(x - 1, y - 1) + Lum(x + 1, y - 1)
                           - 2 * Lum(x - 1, y) + 2 * Lum(x + 1, y)
                           - Lum(x - 1, y + 1) + Lum(x + 1, y + 1);

                    int gy = -Lum(x - 1, y - 1) - 2 * Lum(x, y - 1) - Lum(x + 1, y - 1)
                           + Lum(x - 1, y + 1) + 2 * Lum(x, y + 1) + Lum(x + 1, y + 1);

                    int mag = (int)Math.Sqrt(gx * gx + gy * gy);
                    byte val = mag > threshold ? (byte)Math.Clamp(mag, 0, 255) : (byte)0;

                    int dstOff = (y * w + x) * bpp;
                    dstPtr[dstOff] = val;
                    dstPtr[dstOff + 1] = val;
                    dstPtr[dstOff + 2] = val;
                    if (bpp > 3) dstPtr[dstOff + 3] = 255;
                }
            }
        }

        return result;
    }

    private static int GetInt(Dictionary<string, object>? p, string key, int def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch
        {
            int i => i,
            float f => (int)f,
            double d => (int)d,
            string s when int.TryParse(s, out var pi) => pi,
            _ => def,
        };
    }
}

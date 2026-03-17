using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Isothermal Filter — highlights only a specific intensity/temperature range in bright red.
/// Used to isolate overheating zones (e.g., 80-90°C mapped to 80-90 pixel intensity).
/// Parameters: "lowTemp" (int, 80), "highTemp" (int, 90), "highlightColor" (string, "red")
/// </summary>
public sealed class IsothermalFilter : IImageFilter
{
    public string Name => "Isothermal";
    public string Category => "Thermal";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int lowTemp = GetInt(parameters, "lowTemp", 80);
        int highTemp = GetInt(parameters, "highTemp", 90);

        // Scale to 0-255 range (assume temp range 0-255 for raw thermal data)
        int lowVal = Math.Clamp(lowTemp, 0, 255);
        int highVal = Math.Clamp(highTemp, 0, 255);

        var info = source.Info;
        int w = info.Width, h = info.Height, bpp = info.BytesPerPixel;
        var result = new SKBitmap(info);

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < w * h; i++)
            {
                int off = i * bpp;
                int lum = (int)(0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2]);

                if (lum >= lowVal && lum <= highVal)
                {
                    // Bright red-orange highlight for target range
                    float intensity = (float)(lum - lowVal) / Math.Max(highVal - lowVal, 1);
                    dstPtr[off] = (byte)(200 + 55 * intensity);
                    dstPtr[off + 1] = (byte)(30 * intensity);
                    dstPtr[off + 2] = 0;
                }
                else
                {
                    // Dim grayscale for everything else
                    byte gray = (byte)(lum / 3);
                    dstPtr[off] = gray;
                    dstPtr[off + 1] = gray;
                    dstPtr[off + 2] = gray;
                }
                if (bpp > 3) dstPtr[off + 3] = 255;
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

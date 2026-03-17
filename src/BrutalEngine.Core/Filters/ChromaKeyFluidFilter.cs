using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Chroma-Key Fluid Isolation — targets specific fluid colors (Coolant Blue, Oil Yellow, Hydraulic Red)
/// and boosts their saturation to spot slow-drip leaks on dirty floors.
/// Parameters: "targetHue" (float, 210 = blue), "hueRange" (float, 30), "boostFactor" (float, 2.0)
/// </summary>
public sealed class ChromaKeyFluidFilter : IImageFilter
{
    public string Name => "FluidIsolation";
    public string Category => "Thermal";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float targetHue = GetFloat(parameters, "targetHue", 210f); // Default: coolant blue
        float hueRange = GetFloat(parameters, "hueRange", 30f);
        float boostFactor = GetFloat(parameters, "boostFactor", 2.5f);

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
                float r = srcPtr[off] / 255f;
                float g = srcPtr[off + 1] / 255f;
                float b = srcPtr[off + 2] / 255f;

                // RGB to HSV
                float max = Math.Max(r, Math.Max(g, b));
                float min = Math.Min(r, Math.Min(g, b));
                float delta = max - min;
                float hue = 0, sat = max > 0 ? delta / max : 0, val = max;

                if (delta > 0)
                {
                    if (max == r) hue = 60f * (((g - b) / delta) % 6f);
                    else if (max == g) hue = 60f * ((b - r) / delta + 2f);
                    else hue = 60f * ((r - g) / delta + 4f);
                    if (hue < 0) hue += 360f;
                }

                // Check if pixel is within target hue range
                float hueDiff = Math.Abs(hue - targetHue);
                if (hueDiff > 180) hueDiff = 360 - hueDiff;

                if (hueDiff <= hueRange && sat > 0.1f)
                {
                    // Boost saturation for fluid pixels
                    float newSat = Math.Min(sat * boostFactor, 1.0f);
                    float newVal = Math.Min(val * 1.2f, 1.0f);

                    // HSV to RGB
                    var (nr, ng, nb) = HsvToRgb(hue, newSat, newVal);
                    dstPtr[off] = (byte)(nr * 255);
                    dstPtr[off + 1] = (byte)(ng * 255);
                    dstPtr[off + 2] = (byte)(nb * 255);
                }
                else
                {
                    // Desaturate non-fluid pixels
                    byte gray = (byte)(val * 255 * 0.5f);
                    dstPtr[off] = gray;
                    dstPtr[off + 1] = gray;
                    dstPtr[off + 2] = gray;
                }
                if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
            }
        }
        return result;
    }

    private static (float r, float g, float b) HsvToRgb(float h, float s, float v)
    {
        float c = v * s;
        float x = c * (1 - Math.Abs(h / 60f % 2 - 1));
        float m = v - c;
        float r, g, b;
        if (h < 60) { r = c; g = x; b = 0; }
        else if (h < 120) { r = x; g = c; b = 0; }
        else if (h < 180) { r = 0; g = c; b = x; }
        else if (h < 240) { r = 0; g = x; b = c; }
        else if (h < 300) { r = x; g = 0; b = c; }
        else { r = c; g = 0; b = x; }
        return (r + m, g + m, b + m);
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

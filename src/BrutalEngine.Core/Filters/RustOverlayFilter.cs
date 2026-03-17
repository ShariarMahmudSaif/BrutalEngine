using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Rust/corrosion highlight overlay — isolates orange-red tones in HSV space
/// and renders them as a bright overlay, suppressing background.
/// Critical for metal fatigue inspection.
/// </summary>
public sealed class RustOverlayFilter : IImageFilter
{
    public string Name => "RustOverlay";
    public string Category => "Forensic";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float sensitivity = GetFloat(parameters, "sensitivity", 0.5f);
        var info = source.Info;
        var result = new SKBitmap(info);
        int bpp = info.BytesPerPixel;
        int pixelCount = info.Width * info.Height;

        // Rust hue range in degrees: roughly 0-40 (red-orange)
        float hueMin = 0f;
        float hueMax = 40f + sensitivity * 20f;
        float satMin = 0.2f - sensitivity * 0.1f;

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < pixelCount; i++)
            {
                int off = i * bpp;
                float r = srcPtr[off] / 255f;
                float g = srcPtr[off + 1] / 255f;
                float b = srcPtr[off + 2] / 255f;

                float max = Math.Max(r, Math.Max(g, b));
                float min = Math.Min(r, Math.Min(g, b));
                float delta = max - min;
                float hue = 0f;
                float sat = max > 0 ? delta / max : 0;

                if (delta > 0)
                {
                    if (max == r) hue = 60f * (((g - b) / delta) % 6f);
                    else if (max == g) hue = 60f * ((b - r) / delta + 2f);
                    else hue = 60f * ((r - g) / delta + 4f);
                    if (hue < 0) hue += 360f;
                }

                bool isRust = hue >= hueMin && hue <= hueMax && sat >= satMin && max > 0.15f;

                if (isRust)
                {
                    // Highlight: saturated orange-red overlay
                    dstPtr[off] = (byte)Math.Clamp((int)(srcPtr[off] * 1.3f), 0, 255);
                    dstPtr[off + 1] = (byte)(srcPtr[off + 1] / 3);
                    dstPtr[off + 2] = 0;
                }
                else
                {
                    // Desaturate background
                    byte gray = (byte)(0.299 * srcPtr[off] + 0.587 * srcPtr[off + 1] + 0.114 * srcPtr[off + 2]);
                    dstPtr[off] = gray;
                    dstPtr[off + 1] = gray;
                    dstPtr[off + 2] = gray;
                }
                if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
            }
        }

        return result;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch
        {
            float f => f,
            double d => (float)d,
            int i => i,
            string s when float.TryParse(s, out var pf) => pf,
            _ => def,
        };
    }
}

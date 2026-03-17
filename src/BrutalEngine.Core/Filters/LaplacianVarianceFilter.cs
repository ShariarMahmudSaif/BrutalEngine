using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Laplacian variance — flags blurry/out-of-focus images that aren't sharp enough for audit.
/// Low variance = blurry. High variance = sharp.
/// Returns the image with a quality badge overlay.
/// Parameter: "blurThreshold" (float, default 100)
/// </summary>
public sealed class LaplacianVarianceFilter : IImageFilter
{
    public string Name => "LaplacianVariance";
    public string Category => "Forensic";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float threshold = GetFloat(parameters, "blurThreshold", 100f);
        var info = source.Info;
        int w = info.Width, h = info.Height, bpp = info.BytesPerPixel;

        // Compute Laplacian
        float[] laplValues = new float[w * h];
        double sum = 0, sumSq = 0;
        int count = 0;

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();

            for (int y = 1; y < h - 1; y++)
            {
                for (int x = 1; x < w - 1; x++)
                {
                    float Lum(int px, int py)
                    {
                        int off = (py * w + px) * bpp;
                        return 0.299f * srcPtr[off] + 0.587f * srcPtr[off + 1] + 0.114f * srcPtr[off + 2];
                    }

                    // Laplacian kernel: [0,1,0; 1,-4,1; 0,1,0]
                    float lapl = Lum(x, y - 1) + Lum(x - 1, y) + Lum(x + 1, y) + Lum(x, y + 1) - 4 * Lum(x, y);
                    laplValues[y * w + x] = lapl;
                    sum += lapl;
                    sumSq += lapl * lapl;
                    count++;
                }
            }
        }

        double mean = sum / Math.Max(count, 1);
        double variance = sumSq / Math.Max(count, 1) - mean * mean;
        bool isSharp = variance >= threshold;

        // Create result: edge-enhanced view with quality overlay
        var result = new SKBitmap(info);
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < w * h; i++)
            {
                int off = i * bpp;
                float lapl = Math.Abs(laplValues[i]);
                byte edge = (byte)Math.Clamp((int)(lapl * 2), 0, 255);

                // Blend: original + edge highlight
                dstPtr[off] = (byte)Math.Clamp(srcPtr[off] + edge / 3, 0, 255);
                dstPtr[off + 1] = (byte)Math.Clamp(srcPtr[off + 1] + edge / 3, 0, 255);
                dstPtr[off + 2] = (byte)Math.Clamp(srcPtr[off + 2] + edge / 3, 0, 255);
                if (bpp > 3) dstPtr[off + 3] = 255;
            }
        }

        // Draw quality badge
        using var canvas = new SKCanvas(result);
        using var bgPaint = new SKPaint
        {
            Color = isSharp ? new SKColor(0x00, 0xAA, 0x00, 0xCC) : new SKColor(0xCC, 0x00, 0x00, 0xCC),
            Style = SKPaintStyle.Fill,
        };
        canvas.DrawRect(10, 10, 350, 40, bgPaint);

        using var textPaint = new SKPaint
        {
            Color = SKColors.White,
            TextSize = 18,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold),
        };
        string label = isSharp
            ? $"SHARP — Variance: {variance:F1}"
            : $"BLURRY — Variance: {variance:F1} < {threshold:F0}";
        canvas.DrawText(label, 20, 36, textPaint);

        return result;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

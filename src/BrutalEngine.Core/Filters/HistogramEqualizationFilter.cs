using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Histogram equalization for contrast enhancement in low-visibility industrial images.
/// Operates on luminance channel, preserving color.
/// </summary>
public sealed class HistogramEqualizationFilter : IImageFilter
{
    public string Name => "HistogramEq";
    public string Category => "Industrial";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        var info = source.Info;
        var result = new SKBitmap(info);

        // Build luminance histogram
        int[] histogram = new int[256];
        int pixelCount = info.Width * info.Height;

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            int bpp = info.BytesPerPixel;

            for (int i = 0; i < pixelCount; i++)
            {
                int offset = i * bpp;
                byte r = srcPtr[offset];
                byte g = srcPtr[offset + 1];
                byte b = srcPtr[offset + 2];
                int lum = (int)(0.299 * r + 0.587 * g + 0.114 * b);
                histogram[Math.Clamp(lum, 0, 255)]++;
            }

            // Build CDF
            int[] cdf = new int[256];
            cdf[0] = histogram[0];
            for (int i = 1; i < 256; i++)
                cdf[i] = cdf[i - 1] + histogram[i];

            int cdfMin = 0;
            for (int i = 0; i < 256; i++)
            {
                if (cdf[i] > 0) { cdfMin = cdf[i]; break; }
            }

            // Build lookup table
            byte[] lut = new byte[256];
            float denominator = Math.Max(pixelCount - cdfMin, 1);
            for (int i = 0; i < 256; i++)
            {
                lut[i] = (byte)Math.Clamp((int)((cdf[i] - cdfMin) / denominator * 255f), 0, 255);
            }

            // Apply equalization
            var dstPtr = (byte*)result.GetPixels().ToPointer();
            for (int i = 0; i < pixelCount; i++)
            {
                int offset = i * bpp;
                byte r = srcPtr[offset];
                byte g = srcPtr[offset + 1];
                byte b = srcPtr[offset + 2];

                int lum = (int)(0.299 * r + 0.587 * g + 0.114 * b);
                lum = Math.Clamp(lum, 0, 255);
                float scale = lum > 0 ? (float)lut[lum] / lum : 1f;

                dstPtr[offset] = (byte)Math.Clamp((int)(r * scale), 0, 255);
                dstPtr[offset + 1] = (byte)Math.Clamp((int)(g * scale), 0, 255);
                dstPtr[offset + 2] = (byte)Math.Clamp((int)(b * scale), 0, 255);
                if (bpp > 3) dstPtr[offset + 3] = srcPtr[offset + 3]; // alpha
            }
        }

        return result;
    }
}

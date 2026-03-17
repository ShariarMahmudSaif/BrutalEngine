using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Thermal false-color mapping — maps grayscale intensity to thermal palette.
/// Crucial for thermal + visible fusion analysis.
/// </summary>
public sealed class ThermalMapFilter : IImageFilter
{
    public string Name => "ThermalMap";
    public string Category => "Forensic";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        var info = source.Info;
        var result = new SKBitmap(info);
        int pixelCount = info.Width * info.Height;
        int bpp = info.BytesPerPixel;

        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < pixelCount; i++)
            {
                int off = i * bpp;
                int lum = (int)(0.299 * srcPtr[off] + 0.587 * srcPtr[off + 1] + 0.114 * srcPtr[off + 2]);
                lum = Math.Clamp(lum, 0, 255);

                var (r, g, b) = MapToThermal(lum);
                dstPtr[off] = r;
                dstPtr[off + 1] = g;
                dstPtr[off + 2] = b;
                if (bpp > 3) dstPtr[off + 3] = 255;
            }
        }

        return result;
    }

    private static (byte r, byte g, byte b) MapToThermal(int v)
    {
        // Iron palette: black -> blue -> magenta -> red -> yellow -> white
        float t = v / 255f;

        if (t < 0.2f)
        {
            float s = t / 0.2f;
            return ((byte)(s * 100), 0, (byte)(s * 180));
        }
        if (t < 0.4f)
        {
            float s = (t - 0.2f) / 0.2f;
            return ((byte)(100 + s * 155), 0, (byte)(180 - s * 30));
        }
        if (t < 0.6f)
        {
            float s = (t - 0.4f) / 0.2f;
            return (255, (byte)(s * 180), (byte)(150 - s * 150));
        }
        if (t < 0.8f)
        {
            float s = (t - 0.6f) / 0.2f;
            return (255, (byte)(180 + s * 75), 0);
        }
        {
            float s = (t - 0.8f) / 0.2f;
            return (255, 255, (byte)(s * 255));
        }
    }
}

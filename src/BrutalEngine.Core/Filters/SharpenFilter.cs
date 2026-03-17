using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Unsharp mask sharpening filter.
/// Parameters: "amount" (float, 0.5), "radius" (float, 1.0)
/// </summary>
public sealed class SharpenFilter : IImageFilter
{
    public string Name => "Sharpen";
    public string Category => "Industrial";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float amount = GetFloat(parameters, "amount", 0.5f);
        float radius = GetFloat(parameters, "radius", 1.0f);

        var info = source.Info;

        // Create blurred version
        var blurred = new SKBitmap(info);
        using (var canvas = new SKCanvas(blurred))
        using (var paint = new SKPaint { ImageFilter = SKImageFilter.CreateBlur(radius, radius) })
        {
            canvas.DrawBitmap(source, 0, 0, paint);
        }

        // Unsharp mask: result = source + amount * (source - blurred)
        var result = new SKBitmap(info);
        unsafe
        {
            var srcPtr = (byte*)source.GetPixels().ToPointer();
            var blurPtr = (byte*)blurred.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();
            int total = info.Width * info.Height * info.BytesPerPixel;

            for (int i = 0; i < total; i++)
            {
                float s = srcPtr[i];
                float b = blurPtr[i];
                float v = s + amount * (s - b);
                dstPtr[i] = (byte)Math.Clamp(v, 0, 255);
            }
        }

        blurred.Dispose();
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

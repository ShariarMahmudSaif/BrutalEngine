using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// AI-style upscaler — high-quality bicubic upscale with optional unsharp-mask sharpening.
/// Parameters: "scale" (float, 2.0, 1.5..4.0), "sharpen" (bool, true)
/// </summary>
public sealed class UpscaleFilter : IImageFilter
{
    public string Name => "Upscale";
    public string Category => "Transform";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float scale = Math.Clamp(GetFloat(parameters, "scale", 2.0f), 1.1f, 4.0f);
        bool sharpen = GetBool(parameters, "sharpen", true);

        int nw = (int)(source.Width * scale);
        int nh = (int)(source.Height * scale);

        var info = new SKImageInfo(nw, nh, source.ColorType, source.AlphaType);
        var upscaled = new SKBitmap(info);

        using (var canvas = new SKCanvas(upscaled))
        using (var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true })
        {
            canvas.DrawBitmap(source, new SKRect(0, 0, nw, nh), paint);
            canvas.Flush();
        }

        if (!sharpen) return upscaled;

        // Unsharp mask: sharpen = original + (original - blur) * amount
        return ApplyUnsharpMask(upscaled, 0.5f, 1.0f);
    }

    private static SKBitmap ApplyUnsharpMask(SKBitmap bmp, float radius, float amount)
    {
        // Create blurred version
        var blurred = new SKBitmap(bmp.Info);
        using (var canvas = new SKCanvas(blurred))
        using (var paint = new SKPaint())
        {
            paint.ImageFilter = SKImageFilter.CreateBlur(radius * 2, radius * 2);
            canvas.DrawBitmap(bmp, 0, 0, paint);
            canvas.Flush();
        }

        // USM: result = original + (original - blurred) * amount
        int bpp = bmp.Info.BytesPerPixel;
        int total = bmp.Width * bmp.Height;
        var result = new SKBitmap(bmp.Info);

        unsafe
        {
            var srcPtr = (byte*)bmp.GetPixels().ToPointer();
            var blrPtr = (byte*)blurred.GetPixels().ToPointer();
            var dstPtr = (byte*)result.GetPixels().ToPointer();

            for (int i = 0; i < total; i++)
            {
                int off = i * bpp;
                for (int c = 0; c < 3; c++)
                {
                    float orig = srcPtr[off + c];
                    float blur = blrPtr[off + c];
                    float sharp = orig + (orig - blur) * amount;
                    dstPtr[off + c] = (byte)Math.Clamp(sharp, 0, 255);
                }
                if (bpp > 3) dstPtr[off + 3] = srcPtr[off + 3];
            }
        }

        blurred.Dispose();
        return result;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }

    private static bool GetBool(Dictionary<string, object>? p, string key, bool def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { bool b => b, string s => s.Equals("true", StringComparison.OrdinalIgnoreCase), int i => i != 0, _ => def };
    }
}

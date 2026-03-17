using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Brightness / Contrast adjustment.
/// Parameters: "brightness" (float, -100..100, default 0), "contrast" (float, -100..100, default 0)
/// </summary>
public sealed class BrightnessContrastFilter : IImageFilter
{
    public string Name => "BrightnessContrast";
    public string Category => "Industrial";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float brightness = GetFloat(parameters, "brightness", 0f);
        float contrast = GetFloat(parameters, "contrast", 0f);

        // Convert to matrix coefficients
        float contrastFactor = (259f * (contrast + 255f)) / (255f * (259f - contrast));
        float brightnessOffset = brightness;

        float intercept = 128f * (1f - contrastFactor) + brightnessOffset;

        var info = source.Info;
        var result = new SKBitmap(info);

        using var canvas = new SKCanvas(result);
        using var paint = new SKPaint
        {
            ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
            {
                contrastFactor, 0, 0, 0, intercept / 255f,
                0, contrastFactor, 0, 0, intercept / 255f,
                0, 0, contrastFactor, 0, intercept / 255f,
                0, 0, 0, 1, 0,
            }),
        };
        canvas.DrawBitmap(source, 0, 0, paint);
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

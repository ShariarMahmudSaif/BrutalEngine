using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Gaussian blur / denoise filter using SkiaSharp image filter.
/// Parameter: "radius" (float, default 2.0)
/// </summary>
public sealed class DenoiseFilter : IImageFilter
{
    public string Name => "Denoise";
    public string Category => "Industrial";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float radius = GetFloat(parameters, "radius", 2.0f);

        var info = source.Info;
        var result = new SKBitmap(info);

        using var canvas = new SKCanvas(result);
        using var paint = new SKPaint
        {
            ImageFilter = SKImageFilter.CreateBlur(radius, radius),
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

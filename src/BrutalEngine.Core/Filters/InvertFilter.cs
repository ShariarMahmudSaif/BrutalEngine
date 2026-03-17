using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Inverts colors — useful for thermal overlay analysis.
/// </summary>
public sealed class InvertFilter : IImageFilter
{
    public string Name => "Invert";
    public string Category => "Industrial";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        var info = source.Info;
        var result = new SKBitmap(info);

        using var canvas = new SKCanvas(result);
        using var paint = new SKPaint
        {
            ColorFilter = SKColorFilter.CreateColorMatrix(new float[]
            {
                -1,  0,  0, 0, 255,
                 0, -1,  0, 0, 255,
                 0,  0, -1, 0, 255,
                 0,  0,  0, 1,   0,
            }),
        };
        canvas.DrawBitmap(source, 0, 0, paint);
        return result;
    }
}

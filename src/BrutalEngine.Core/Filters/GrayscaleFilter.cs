using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Grayscale conversion (industrial inspection standard view).
/// </summary>
public sealed class GrayscaleFilter : IImageFilter
{
    public string Name => "Grayscale";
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
                0.299f, 0.587f, 0.114f, 0, 0,
                0.299f, 0.587f, 0.114f, 0, 0,
                0.299f, 0.587f, 0.114f, 0, 0,
                0,      0,      0,      1, 0,
            }),
        };
        canvas.DrawBitmap(source, 0, 0, paint);
        return result;
    }
}

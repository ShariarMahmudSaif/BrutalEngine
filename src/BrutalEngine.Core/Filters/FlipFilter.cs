using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Flip — horizontal or vertical mirror.
/// Parameters: "direction" ("horizontal"|"vertical", default "horizontal")
/// </summary>
public sealed class FlipFilter : IImageFilter
{
    public string Name => "Flip";
    public string Category => "Transform";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        string direction = GetStr(parameters, "direction", "horizontal");
        bool horiz = direction.StartsWith("h", StringComparison.OrdinalIgnoreCase);

        int w = source.Width, h = source.Height;
        var info = source.Info;
        var result = new SKBitmap(info);
        using var canvas = new SKCanvas(result);

        if (horiz)
        {
            canvas.Scale(-1, 1, w / 2f, 0);
        }
        else
        {
            canvas.Scale(1, -1, 0, h / 2f);
        }

        canvas.DrawBitmap(source, 0, 0);
        canvas.Flush();
        return result;
    }

    private static string GetStr(Dictionary<string, object>? p, string key, string def) =>
        p is not null && p.TryGetValue(key, out var val) && val is string s ? s : def;
}

using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Crop — extract a rectangular region.
/// Parameters: "x" (int), "y" (int), "width" (int), "height" (int) — all in pixels
/// </summary>
public sealed class CropFilter : IImageFilter
{
    public string Name => "Crop";
    public string Category => "Transform";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int x = Math.Max(0, GetInt(parameters, "x", 0));
        int y = Math.Max(0, GetInt(parameters, "y", 0));
        int w = GetInt(parameters, "width", source.Width);
        int h = GetInt(parameters, "height", source.Height);

        // Clamp to source bounds
        x = Math.Min(x, source.Width - 1);
        y = Math.Min(y, source.Height - 1);
        w = Math.Min(w, source.Width - x);
        h = Math.Min(h, source.Height - y);
        if (w <= 0 || h <= 0) return source.Copy();

        var rect = new SKRectI(x, y, x + w, y + h);
        var result = new SKBitmap(w, h, source.ColorType, source.AlphaType);

        using var canvas = new SKCanvas(result);
        canvas.DrawBitmap(source, rect, new SKRect(0, 0, w, h));
        canvas.Flush();
        return result;
    }

    private static int GetInt(Dictionary<string, object>? p, string key, int def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { int i => i, float f => (int)f, double d => (int)d, string s when int.TryParse(s, out var pi) => pi, _ => def };
    }
}

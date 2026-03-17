using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Resize / Upscale — high-quality Lanczos-like resize via SkiaSharp.
/// Parameters: "width" (int), "height" (int), "mode" ("fit"|"fill"|"stretch", default "fit")
/// If only one dimension is specified, the other is calculated to maintain aspect ratio.
/// </summary>
public sealed class ResizeFilter : IImageFilter
{
    public string Name => "Resize";
    public string Category => "Transform";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        int targetW = GetInt(parameters, "width", 0);
        int targetH = GetInt(parameters, "height", 0);
        string mode = GetStr(parameters, "mode", "fit");

        if (targetW <= 0 && targetH <= 0) return source.Copy();

        float srcAspect = (float)source.Width / source.Height;

        if (targetW <= 0) targetW = (int)(targetH * srcAspect);
        if (targetH <= 0) targetH = (int)(targetW / srcAspect);

        targetW = Math.Max(1, targetW);
        targetH = Math.Max(1, targetH);

        if (mode == "fit")
        {
            float scale = Math.Min((float)targetW / source.Width, (float)targetH / source.Height);
            targetW = (int)(source.Width * scale);
            targetH = (int)(source.Height * scale);
        }
        else if (mode == "fill")
        {
            float scale = Math.Max((float)targetW / source.Width, (float)targetH / source.Height);
            targetW = (int)(source.Width * scale);
            targetH = (int)(source.Height * scale);
        }
        // "stretch" uses targetW/targetH as-is

        var info = new SKImageInfo(targetW, targetH, source.ColorType, source.AlphaType);
        var result = new SKBitmap(info);

        using var canvas = new SKCanvas(result);
        using var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true
        };

        canvas.DrawBitmap(source, new SKRect(0, 0, targetW, targetH), paint);
        canvas.Flush();
        return result;
    }

    private static int GetInt(Dictionary<string, object>? p, string key, int def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { int i => i, float f => (int)f, double d => (int)d, string s when int.TryParse(s, out var pi) => pi, _ => def };
    }

    private static string GetStr(Dictionary<string, object>? p, string key, string def) =>
        p is not null && p.TryGetValue(key, out var val) && val is string s ? s : def;
}

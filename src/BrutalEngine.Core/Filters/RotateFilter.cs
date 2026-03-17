using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Rotate — 90° CW, 90° CCW, 180°, or free-angle rotation.
/// Parameters: "angle" (float, degrees: 90, 180, 270, or any value)
/// </summary>
public sealed class RotateFilter : IImageFilter
{
    public string Name => "Rotate";
    public string Category => "Transform";

    public SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null)
    {
        float angle = GetFloat(parameters, "angle", 90f);

        // Fast path for orthogonal rotations
        if (angle % 90 == 0)
            return RotateOrthogonal(source, ((int)angle % 360 + 360) % 360);

        return RotateFreeAngle(source, angle);
    }

    private static SKBitmap RotateOrthogonal(SKBitmap source, int angle)
    {
        int w = source.Width, h = source.Height;
        bool swap = angle == 90 || angle == 270;
        int nw = swap ? h : w, nh = swap ? w : h;

        var info = new SKImageInfo(nw, nh, source.ColorType, source.AlphaType);
        var result = new SKBitmap(info);
        using var canvas = new SKCanvas(result);

        canvas.Translate(nw / 2f, nh / 2f);
        canvas.RotateDegrees(angle);
        canvas.Translate(-w / 2f, -h / 2f);
        canvas.DrawBitmap(source, 0, 0);
        canvas.Flush();
        return result;
    }

    private static SKBitmap RotateFreeAngle(SKBitmap source, float angle)
    {
        float rad = angle * MathF.PI / 180f;
        float cos = MathF.Abs(MathF.Cos(rad)), sin = MathF.Abs(MathF.Sin(rad));
        int nw = (int)(source.Width * cos + source.Height * sin);
        int nh = (int)(source.Width * sin + source.Height * cos);

        var info = new SKImageInfo(nw, nh, source.ColorType, source.AlphaType);
        var result = new SKBitmap(info);
        using var canvas = new SKCanvas(result);
        using var paint = new SKPaint { FilterQuality = SKFilterQuality.High, IsAntialias = true };

        canvas.Clear(SKColors.Transparent);
        canvas.Translate(nw / 2f, nh / 2f);
        canvas.RotateDegrees(angle);
        canvas.Translate(-source.Width / 2f, -source.Height / 2f);
        canvas.DrawBitmap(source, 0, 0, paint);
        canvas.Flush();
        return result;
    }

    private static float GetFloat(Dictionary<string, object>? p, string key, float def)
    {
        if (p is null || !p.TryGetValue(key, out var val)) return def;
        return val switch { float f => f, double d => (float)d, int i => i, string s when float.TryParse(s, out var pf) => pf, _ => def };
    }
}

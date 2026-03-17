using SkiaSharp;

namespace BrutalEngine.Core.Pipeline;

/// <summary>
/// GPU-accelerated renderer using SkiaSharp's GPU backend.
/// Handles viewport rendering with zoom/pan and overlay compositing.
/// </summary>
public sealed class GpuRenderer : IDisposable
{
    private GRContext? _grContext;
    private SKSurface? _surface;
    private int _surfaceWidth;
    private int _surfaceHeight;

    // Viewport state
    public float Zoom { get; set; } = 1.0f;
    public float PanX { get; set; }
    public float PanY { get; set; }

    public void InitializeGpu(GRContext grContext)
    {
        _grContext = grContext;
    }

    public void EnsureSurface(int width, int height)
    {
        if (_surface != null && _surfaceWidth == width && _surfaceHeight == height)
            return;

        _surface?.Dispose();

        if (_grContext != null)
        {
            var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            _surface = SKSurface.Create(_grContext, false, info);
        }
        else
        {
            var info = new SKImageInfo(width, height);
            _surface = SKSurface.Create(info);
        }

        _surfaceWidth = width;
        _surfaceHeight = height;
    }

    /// <summary>
    /// Renders a bitmap to the viewport canvas with current zoom/pan state.
    /// </summary>
    public void RenderToCanvas(SKCanvas canvas, SKBitmap? bitmap, int canvasWidth, int canvasHeight)
    {
        canvas.Clear(new SKColor(0x1A, 0x1A, 0x1A)); // Brutal dark background

        if (bitmap is null) return;

        canvas.Save();
        canvas.Translate(canvasWidth / 2f + PanX, canvasHeight / 2f + PanY);
        canvas.Scale(Zoom);
        canvas.Translate(-bitmap.Width / 2f, -bitmap.Height / 2f);

        using var paint = new SKPaint
        {
            FilterQuality = SKFilterQuality.High,
            IsAntialias = true,
        };

        canvas.DrawBitmap(bitmap, 0, 0, paint);
        canvas.Restore();

        // Draw crosshair at center
        DrawCrosshair(canvas, canvasWidth, canvasHeight);

        // Draw zoom indicator
        DrawZoomBadge(canvas, canvasWidth, canvasHeight);
    }

    /// <summary>
    /// Renders pixel grid overlay when zoomed in past 800%.
    /// </summary>
    public void RenderPixelGrid(SKCanvas canvas, SKBitmap bitmap, int canvasWidth, int canvasHeight)
    {
        if (Zoom < 8f) return;

        canvas.Save();
        canvas.Translate(canvasWidth / 2f + PanX, canvasHeight / 2f + PanY);
        canvas.Scale(Zoom);
        canvas.Translate(-bitmap.Width / 2f, -bitmap.Height / 2f);

        using var gridPaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0x30),
            StrokeWidth = 1f / Zoom,
            Style = SKPaintStyle.Stroke,
        };

        // Only draw grid for visible area
        float visibleLeft = Math.Max(0, (-canvasWidth / 2f - PanX) / Zoom + bitmap.Width / 2f);
        float visibleTop = Math.Max(0, (-canvasHeight / 2f - PanY) / Zoom + bitmap.Height / 2f);
        float visibleRight = Math.Min(bitmap.Width, (canvasWidth / 2f - PanX) / Zoom + bitmap.Width / 2f);
        float visibleBottom = Math.Min(bitmap.Height, (canvasHeight / 2f - PanY) / Zoom + bitmap.Height / 2f);

        for (int x = (int)visibleLeft; x <= (int)visibleRight; x++)
            canvas.DrawLine(x, visibleTop, x, visibleBottom, gridPaint);
        for (int y = (int)visibleTop; y <= (int)visibleBottom; y++)
            canvas.DrawLine(visibleLeft, y, visibleRight, y, gridPaint);

        canvas.Restore();
    }

    public void ZoomIn() => Zoom = Math.Min(Zoom * 1.25f, 64f);
    public void ZoomOut() => Zoom = Math.Max(Zoom / 1.25f, 0.01f);
    public void ZoomFit(int imageWidth, int imageHeight, int canvasWidth, int canvasHeight)
    {
        float scaleX = (float)canvasWidth / imageWidth;
        float scaleY = (float)canvasHeight / imageHeight;
        Zoom = Math.Min(scaleX, scaleY) * 0.95f;
        PanX = 0;
        PanY = 0;
    }
    public void ZoomActual() { Zoom = 1f; PanX = 0; PanY = 0; }

    private static void DrawCrosshair(SKCanvas canvas, int w, int h)
    {
        using var paint = new SKPaint
        {
            Color = new SKColor(0xFF, 0x6B, 0x00, 0x60), // Brutal orange
            StrokeWidth = 1,
            Style = SKPaintStyle.Stroke,
        };
        float cx = w / 2f, cy = h / 2f;
        canvas.DrawLine(cx - 20, cy, cx + 20, cy, paint);
        canvas.DrawLine(cx, cy - 20, cx, cy + 20, paint);
    }

    private void DrawZoomBadge(SKCanvas canvas, int w, int h)
    {
        string text = $"{Zoom * 100:F0}%";
        using var paint = new SKPaint
        {
            Color = new SKColor(0xFF, 0x6B, 0x00),
            TextSize = 14,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold),
        };
        canvas.DrawText(text, w - 80, h - 16, paint);
    }

    public void Dispose()
    {
        _surface?.Dispose();
        _surface = null;
    }
}

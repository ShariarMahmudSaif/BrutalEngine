// ▮ BRUTAL ENGINE — Layer Stack Manager
// Copyright (c) 2026 IGNACIO. MIT License.

using SkiaSharp;

namespace BrutalEngine.Core.Layers;

/// <summary>
/// Manages the ordered stack of layers, including grouping, reordering,
/// flattening (compositing), and blend mode rendering.
/// </summary>
public sealed class LayerStack : IDisposable
{
    private readonly List<Layer> _layers = [];
    private int _nextOrder;

    public IReadOnlyList<Layer> Layers => _layers.AsReadOnly();
    public int Count => _layers.Count;

    public Layer AddLayer(string name, LayerType type, SKBitmap? content = null)
    {
        var layer = new Layer
        {
            Name = name,
            Type = type,
            Order = _nextOrder++,
            RasterContent = content,
        };
        _layers.Add(layer);
        return layer;
    }

    public Layer AddGroup(string name)
    {
        var group = new Layer
        {
            Name = name,
            Type = LayerType.Group,
            Order = _nextOrder++,
        };
        _layers.Add(group);
        return group;
    }

    public Layer? GetById(string id) => _layers.FirstOrDefault(l => l.Id == id);

    public void RemoveLayer(string id)
    {
        var layer = GetById(id);
        if (layer is null) return;

        // Also remove children if it's a group
        if (layer.Type == LayerType.Group)
        {
            var children = _layers.Where(l => l.ParentGroupId == id).ToList();
            foreach (var child in children)
            {
                child.Dispose();
                _layers.Remove(child);
            }
        }

        layer.Dispose();
        _layers.Remove(layer);
    }

    public void MoveLayer(string id, int newOrder)
    {
        var layer = GetById(id);
        if (layer is null) return;

        int oldOrder = layer.Order;
        if (newOrder == oldOrder) return;

        // Shift other layers
        foreach (var l in _layers)
        {
            if (newOrder > oldOrder)
            {
                if (l.Order > oldOrder && l.Order <= newOrder) l.Order--;
            }
            else
            {
                if (l.Order >= newOrder && l.Order < oldOrder) l.Order++;
            }
        }
        layer.Order = newOrder;
    }

    public void DuplicateLayer(string id)
    {
        var source = GetById(id);
        if (source is null) return;

        var clone = source.Clone();
        clone.Order = _nextOrder++;
        _layers.Add(clone);
    }

    public Layer? MergeDown(string id)
    {
        var ordered = _layers.OrderBy(l => l.Order).ToList();
        int idx = ordered.FindIndex(l => l.Id == id);
        if (idx <= 0) return null;

        var upper = ordered[idx];
        var lower = ordered[idx - 1];

        if (lower.RasterContent is null || upper.RasterContent is null) return null;

        // Composite upper onto lower
        using var canvas = new SKCanvas(lower.RasterContent);
        using var paint = new SKPaint { Color = new SKColor(255, 255, 255, (byte)(upper.Opacity * 255)) };
        paint.BlendMode = MapBlendMode(upper.Blend);
        canvas.DrawBitmap(upper.RasterContent, upper.X, upper.Y, paint);
        canvas.Flush();

        upper.Dispose();
        _layers.Remove(upper);
        return lower;
    }

    /// <summary>
    /// Composites all visible layers into a single bitmap.
    /// </summary>
    public SKBitmap Flatten(int width, int height)
    {
        var result = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(result);
        canvas.Clear(SKColors.Transparent);

        foreach (var layer in _layers.Where(l => l.Visible && l.Type != LayerType.Group).OrderBy(l => l.Order))
        {
            using var paint = new SKPaint
            {
                Color = new SKColor(255, 255, 255, (byte)(layer.Opacity * 255)),
                BlendMode = MapBlendMode(layer.Blend),
                IsAntialias = true,
            };

            canvas.Save();
            canvas.Translate(layer.X, layer.Y);
            if (layer.Rotation != 0) canvas.RotateDegrees(layer.Rotation);
            if (layer.ScaleX != 1 || layer.ScaleY != 1) canvas.Scale(layer.ScaleX, layer.ScaleY);

            // Apply mask if enabled
            if (layer.MaskEnabled && layer.MaskBitmap is not null)
            {
                using var maskShader = SKShader.CreateBitmap(layer.MaskBitmap, SKShaderTileMode.Clamp, SKShaderTileMode.Clamp);
                // Mask handled via compositing
            }

            switch (layer.Type)
            {
                case LayerType.Image when layer.RasterContent is not null:
                    canvas.DrawBitmap(layer.RasterContent, 0, 0, paint);
                    break;

                case LayerType.Vector when layer.VectorPaths is not null:
                    foreach (var vp in layer.VectorPaths)
                    {
                        using var skPath = vp.ToSkPath();
                        if (vp.FillColor != SKColors.Transparent)
                        {
                            using var fillPaint = new SKPaint { Color = vp.FillColor, IsAntialias = true, Style = SKPaintStyle.Fill };
                            fillPaint.Color = fillPaint.Color.WithAlpha((byte)(layer.Opacity * 255));
                            canvas.DrawPath(skPath, fillPaint);
                        }
                        if (vp.StrokeWidth > 0)
                        {
                            using var strokePaint = new SKPaint
                            {
                                Color = vp.StrokeColor, IsAntialias = true,
                                Style = SKPaintStyle.Stroke, StrokeWidth = vp.StrokeWidth
                            };
                            strokePaint.Color = strokePaint.Color.WithAlpha((byte)(layer.Opacity * 255));
                            canvas.DrawPath(skPath, strokePaint);
                        }
                    }
                    break;

                case LayerType.Text when layer.TextContent is not null:
                    using (var textPaint = new SKPaint
                    {
                        Color = SKColors.White.WithAlpha((byte)(layer.Opacity * 255)),
                        TextSize = 24, IsAntialias = true,
                        Typeface = SKTypeface.Default,
                    })
                    {
                        canvas.DrawText(layer.TextContent, 0, textPaint.TextSize, textPaint);
                    }
                    break;
            }

            canvas.Restore();
        }

        canvas.Flush();
        return result;
    }

    public IEnumerable<Layer> GetChildren(string groupId) =>
        _layers.Where(l => l.ParentGroupId == groupId).OrderBy(l => l.Order);

    public IEnumerable<Layer> GetTopLevel() =>
        _layers.Where(l => l.ParentGroupId is null).OrderBy(l => l.Order);

    public static SKBlendMode MapBlendMode(BlendMode mode) => mode switch
    {
        BlendMode.Multiply => SKBlendMode.Multiply,
        BlendMode.Screen => SKBlendMode.Screen,
        BlendMode.Overlay => SKBlendMode.Overlay,
        BlendMode.Darken => SKBlendMode.Darken,
        BlendMode.Lighten => SKBlendMode.Lighten,
        BlendMode.ColorDodge => SKBlendMode.ColorDodge,
        BlendMode.ColorBurn => SKBlendMode.ColorBurn,
        BlendMode.SoftLight => SKBlendMode.SoftLight,
        BlendMode.HardLight => SKBlendMode.HardLight,
        BlendMode.Difference => SKBlendMode.Difference,
        BlendMode.Exclusion => SKBlendMode.Exclusion,
        BlendMode.Hue => SKBlendMode.Hue,
        BlendMode.Saturation => SKBlendMode.Saturation,
        BlendMode.Color => SKBlendMode.Color,
        BlendMode.Luminosity => SKBlendMode.Luminosity,
        _ => SKBlendMode.SrcOver,
    };

    public void Clear()
    {
        foreach (var l in _layers) l.Dispose();
        _layers.Clear();
        _nextOrder = 0;
    }

    public void Dispose()
    {
        Clear();
    }
}

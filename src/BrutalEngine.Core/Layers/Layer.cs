// ▮ BRUTAL ENGINE — Layer System
// Copyright (c) 2026 IGNACIO. MIT License.

using SkiaSharp;

namespace BrutalEngine.Core.Layers;

public enum LayerType
{
    Vector,
    Text,
    Image,
    Adjustment,
    Group
}

public enum BlendMode
{
    Normal,
    Multiply,
    Screen,
    Overlay,
    Darken,
    Lighten,
    ColorDodge,
    ColorBurn,
    SoftLight,
    HardLight,
    Difference,
    Exclusion,
    Hue,
    Saturation,
    Color,
    Luminosity
}

/// <summary>
/// Base layer in the Brutal Engine layer stack.
/// Supports visibility, locking, opacity, blend modes, grouping, and masks.
/// </summary>
public class Layer
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..12];
    public string Name { get; set; } = "Layer";
    public LayerType Type { get; set; } = LayerType.Image;
    public bool Visible { get; set; } = true;
    public bool Locked { get; set; }
    public float Opacity { get; set; } = 1.0f;
    public BlendMode Blend { get; set; } = BlendMode.Normal;
    public int Order { get; set; }

    // Transform
    public float X { get; set; }
    public float Y { get; set; }
    public float Rotation { get; set; }
    public float ScaleX { get; set; } = 1f;
    public float ScaleY { get; set; } = 1f;

    // Grouping
    public string? ParentGroupId { get; set; }

    // Content
    public SKBitmap? RasterContent { get; set; }
    public string? TextContent { get; set; }
    public List<VectorPath>? VectorPaths { get; set; }
    public string? FilterName { get; set; } // For Adjustment layers

    // Mask
    public SKBitmap? MaskBitmap { get; set; }
    public bool MaskEnabled { get; set; }

    // Smart layer / component link
    public string? LinkedComponentId { get; set; }

    public Layer Clone()
    {
        return new Layer
        {
            Id = Guid.NewGuid().ToString("N")[..12],
            Name = Name + " Copy",
            Type = Type,
            Visible = Visible,
            Locked = Locked,
            Opacity = Opacity,
            Blend = Blend,
            Order = Order,
            X = X, Y = Y,
            Rotation = Rotation,
            ScaleX = ScaleX, ScaleY = ScaleY,
            ParentGroupId = ParentGroupId,
            RasterContent = RasterContent?.Copy(),
            TextContent = TextContent,
            VectorPaths = VectorPaths?.Select(p => p.Clone()).ToList(),
            FilterName = FilterName,
            MaskBitmap = MaskBitmap?.Copy(),
            MaskEnabled = MaskEnabled,
            LinkedComponentId = LinkedComponentId,
        };
    }

    public void Dispose()
    {
        RasterContent?.Dispose();
        MaskBitmap?.Dispose();
    }
}

/// <summary>
/// A vector path element within a vector layer.
/// </summary>
public class VectorPath
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public List<PathPoint> Points { get; set; } = [];
    public bool Closed { get; set; }
    public SKColor FillColor { get; set; } = SKColors.Transparent;
    public SKColor StrokeColor { get; set; } = SKColors.White;
    public float StrokeWidth { get; set; } = 2f;

    public SKPath ToSkPath()
    {
        var path = new SKPath();
        if (Points.Count == 0) return path;

        path.MoveTo(Points[0].X, Points[0].Y);
        for (int i = 1; i < Points.Count; i++)
        {
            var pt = Points[i];
            if (pt.HasControlPoints)
                path.CubicTo(Points[i - 1].ControlOut.X, Points[i - 1].ControlOut.Y,
                              pt.ControlIn.X, pt.ControlIn.Y, pt.X, pt.Y);
            else
                path.LineTo(pt.X, pt.Y);
        }
        if (Closed) path.Close();
        return path;
    }

    public VectorPath Clone() => new()
    {
        Id = Guid.NewGuid().ToString("N")[..8],
        Points = Points.Select(p => p.Clone()).ToList(),
        Closed = Closed,
        FillColor = FillColor,
        StrokeColor = StrokeColor,
        StrokeWidth = StrokeWidth,
    };
}

public struct PathPoint
{
    public float X { get; set; }
    public float Y { get; set; }
    public SKPoint ControlIn { get; set; }
    public SKPoint ControlOut { get; set; }
    public bool HasControlPoints { get; set; }

    public PathPoint Clone() => this; // struct copy
}

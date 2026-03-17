// ▮ BRUTAL ENGINE — Vector Engine (Pen Tool, Shape Builder, Boolean Ops)
// Copyright (c) 2026 IGNACIO. MIT License.

using SkiaSharp;
using BrutalEngine.Core.Layers;

namespace BrutalEngine.Core.Vector;

public enum ShapeType
{
    Rectangle,
    Ellipse,
    Line,
    Polygon,
    Star,
    Arrow,
    Triangle
}

/// <summary>
/// Vector shape builder — generates VectorPath objects from parameters.
/// </summary>
public static class ShapeBuilder
{
    public static VectorPath CreateRectangle(float x, float y, float w, float h, float cornerRadius = 0)
    {
        var path = new VectorPath { Closed = true };
        if (cornerRadius <= 0)
        {
            path.Points.AddRange(new[]
            {
                new PathPoint { X = x, Y = y },
                new PathPoint { X = x + w, Y = y },
                new PathPoint { X = x + w, Y = y + h },
                new PathPoint { X = x, Y = y + h },
            });
        }
        else
        {
            float r = Math.Min(cornerRadius, Math.Min(w, h) / 2);
            // Simplified: store corner points, render with rounded rect in ToSkPath override
            path.Points.AddRange(new[]
            {
                new PathPoint { X = x + r, Y = y },
                new PathPoint { X = x + w - r, Y = y },
                new PathPoint { X = x + w, Y = y + r },
                new PathPoint { X = x + w, Y = y + h - r },
                new PathPoint { X = x + w - r, Y = y + h },
                new PathPoint { X = x + r, Y = y + h },
                new PathPoint { X = x, Y = y + h - r },
                new PathPoint { X = x, Y = y + r },
            });
        }
        return path;
    }

    public static VectorPath CreateEllipse(float cx, float cy, float rx, float ry)
    {
        var path = new VectorPath { Closed = true };
        // Approximate with 4 cubic bezier segments
        float k = 0.5522848f; // kappa = 4*(sqrt(2)-1)/3
        float kx = rx * k, ky = ry * k;

        path.Points.AddRange(new[]
        {
            new PathPoint { X = cx, Y = cy - ry, ControlIn = new SKPoint(cx - kx, cy - ry), ControlOut = new SKPoint(cx + kx, cy - ry), HasControlPoints = false },
            new PathPoint { X = cx + rx, Y = cy, ControlIn = new SKPoint(cx + rx, cy - ky), ControlOut = new SKPoint(cx + rx, cy + ky), HasControlPoints = true },
            new PathPoint { X = cx, Y = cy + ry, ControlIn = new SKPoint(cx + kx, cy + ry), ControlOut = new SKPoint(cx - kx, cy + ry), HasControlPoints = true },
            new PathPoint { X = cx - rx, Y = cy, ControlIn = new SKPoint(cx - rx, cy + ky), ControlOut = new SKPoint(cx - rx, cy - ky), HasControlPoints = true },
            new PathPoint { X = cx, Y = cy - ry, ControlIn = new SKPoint(cx - kx, cy - ry), ControlOut = new SKPoint(cx + kx, cy - ry), HasControlPoints = true },
        });
        return path;
    }

    public static VectorPath CreateLine(float x1, float y1, float x2, float y2)
    {
        return new VectorPath
        {
            Closed = false,
            Points = [new PathPoint { X = x1, Y = y1 }, new PathPoint { X = x2, Y = y2 }]
        };
    }

    public static VectorPath CreatePolygon(float cx, float cy, float radius, int sides)
    {
        sides = Math.Max(3, sides);
        var path = new VectorPath { Closed = true };
        for (int i = 0; i < sides; i++)
        {
            float angle = -MathF.PI / 2 + 2 * MathF.PI * i / sides;
            path.Points.Add(new PathPoint
            {
                X = cx + radius * MathF.Cos(angle),
                Y = cy + radius * MathF.Sin(angle),
            });
        }
        return path;
    }

    public static VectorPath CreateStar(float cx, float cy, float outerR, float innerR, int points)
    {
        points = Math.Max(3, points);
        var path = new VectorPath { Closed = true };
        int total = points * 2;
        for (int i = 0; i < total; i++)
        {
            float angle = -MathF.PI / 2 + 2 * MathF.PI * i / total;
            float r = i % 2 == 0 ? outerR : innerR;
            path.Points.Add(new PathPoint
            {
                X = cx + r * MathF.Cos(angle),
                Y = cy + r * MathF.Sin(angle),
            });
        }
        return path;
    }

    public static VectorPath CreateTriangle(float x, float y, float w, float h)
    {
        return new VectorPath
        {
            Closed = true,
            Points =
            [
                new PathPoint { X = x + w / 2, Y = y },
                new PathPoint { X = x + w, Y = y + h },
                new PathPoint { X = x, Y = y + h },
            ]
        };
    }

    public static VectorPath CreateArrow(float x1, float y1, float x2, float y2, float headSize = 12)
    {
        float angle = MathF.Atan2(y2 - y1, x2 - x1);
        float ha1 = angle + MathF.PI * 0.85f;
        float ha2 = angle - MathF.PI * 0.85f;

        return new VectorPath
        {
            Closed = false,
            Points =
            [
                new PathPoint { X = x1, Y = y1 },
                new PathPoint { X = x2, Y = y2 },
                new PathPoint { X = x2 + headSize * MathF.Cos(ha1), Y = y2 + headSize * MathF.Sin(ha1) },
                new PathPoint { X = x2, Y = y2 },
                new PathPoint { X = x2 + headSize * MathF.Cos(ha2), Y = y2 + headSize * MathF.Sin(ha2) },
            ]
        };
    }
}

/// <summary>
/// Boolean operations on SkiaSharp paths (union, subtract, intersect, xor).
/// </summary>
public static class BooleanOps
{
    public static SKPath Union(SKPath a, SKPath b) => a.Op(b, SKPathOp.Union);
    public static SKPath Subtract(SKPath a, SKPath b) => a.Op(b, SKPathOp.Difference);
    public static SKPath Intersect(SKPath a, SKPath b) => a.Op(b, SKPathOp.Intersect);
    public static SKPath Xor(SKPath a, SKPath b) => a.Op(b, SKPathOp.Xor);
    public static SKPath ReverseDifference(SKPath a, SKPath b) => a.Op(b, SKPathOp.ReverseDifference);

    /// <summary>
    /// Convert boolean result back to a VectorPath.
    /// </summary>
    public static VectorPath PathToVectorPath(SKPath skPath)
    {
        var result = new VectorPath { Closed = true };
        using var iter = skPath.CreateIterator(false);
        var pts = new SKPoint[4];
        SKPathVerb verb;
        while ((verb = iter.Next(pts)) != SKPathVerb.Done)
        {
            switch (verb)
            {
                case SKPathVerb.Move:
                    result.Points.Add(new PathPoint { X = pts[0].X, Y = pts[0].Y });
                    break;
                case SKPathVerb.Line:
                    result.Points.Add(new PathPoint { X = pts[1].X, Y = pts[1].Y });
                    break;
                case SKPathVerb.Cubic:
                    result.Points.Add(new PathPoint
                    {
                        X = pts[3].X, Y = pts[3].Y,
                        ControlIn = pts[1], ControlOut = pts[2],
                        HasControlPoints = true,
                    });
                    break;
            }
        }
        return result;
    }
}

/// <summary>
/// Pen tool state machine for drawing bezier paths.
/// </summary>
public sealed class PenTool
{
    private VectorPath? _currentPath;
    private bool _drawing;

    public bool IsDrawing => _drawing;
    public VectorPath? CurrentPath => _currentPath;

    public void BeginPath(float x, float y)
    {
        _currentPath = new VectorPath();
        _currentPath.Points.Add(new PathPoint { X = x, Y = y });
        _drawing = true;
    }

    public void AddPoint(float x, float y, SKPoint? controlIn = null, SKPoint? controlOut = null)
    {
        if (_currentPath is null) return;
        _currentPath.Points.Add(new PathPoint
        {
            X = x, Y = y,
            ControlIn = controlIn ?? default,
            ControlOut = controlOut ?? default,
            HasControlPoints = controlIn.HasValue || controlOut.HasValue,
        });
    }

    public VectorPath? FinishPath(bool closed = false)
    {
        if (_currentPath is null) return null;
        _currentPath.Closed = closed;
        var result = _currentPath;
        _currentPath = null;
        _drawing = false;
        return result;
    }

    public void Cancel()
    {
        _currentPath = null;
        _drawing = false;
    }
}

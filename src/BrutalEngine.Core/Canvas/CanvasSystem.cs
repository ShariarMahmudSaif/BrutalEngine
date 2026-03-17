// ▮ BRUTAL ENGINE — Grid, Ruler & Snapping System
// Copyright (c) 2026 IGNACIO. MIT License.

using SkiaSharp;

namespace BrutalEngine.Core.Canvas;

/// <summary>
/// Configurable grid overlay for the infinite canvas.
/// </summary>
public sealed class GridSettings
{
    public bool Visible { get; set; } = true;
    public float CellSize { get; set; } = 20f; // pixels
    public float SubdivisionSize { get; set; } = 5f;
    public SKColor MajorColor { get; set; } = new SKColor(0xFF, 0x6B, 0x00, 30);
    public SKColor MinorColor { get; set; } = new SKColor(0x66, 0x66, 0x66, 15);
    public bool SnapToGrid { get; set; } = true;

    public float Snap(float value) =>
        SnapToGrid ? MathF.Round(value / CellSize) * CellSize : value;

    public SKPoint Snap(SKPoint point) =>
        new(Snap(point.X), Snap(point.Y));

    public void Render(SKCanvas canvas, SKRect viewport, float zoom)
    {
        if (!Visible) return;
        float adjustedCell = CellSize * zoom;
        if (adjustedCell < 4) return; // Too small to draw

        float adjustedSub = SubdivisionSize * zoom;

        // Minor grid lines
        if (adjustedSub >= 4)
        {
            using var minorPaint = new SKPaint { Color = MinorColor, StrokeWidth = 0.5f, IsAntialias = false };
            float startX = MathF.Floor(viewport.Left / SubdivisionSize) * SubdivisionSize;
            float startY = MathF.Floor(viewport.Top / SubdivisionSize) * SubdivisionSize;
            for (float x = startX; x <= viewport.Right; x += SubdivisionSize)
                canvas.DrawLine(x, viewport.Top, x, viewport.Bottom, minorPaint);
            for (float y = startY; y <= viewport.Bottom; y += SubdivisionSize)
                canvas.DrawLine(viewport.Left, y, viewport.Right, y, minorPaint);
        }

        // Major grid lines
        using var majorPaint = new SKPaint { Color = MajorColor, StrokeWidth = 1f, IsAntialias = false };
        float mStartX = MathF.Floor(viewport.Left / CellSize) * CellSize;
        float mStartY = MathF.Floor(viewport.Top / CellSize) * CellSize;
        for (float x = mStartX; x <= viewport.Right; x += CellSize)
            canvas.DrawLine(x, viewport.Top, x, viewport.Bottom, majorPaint);
        for (float y = mStartY; y <= viewport.Bottom; y += CellSize)
            canvas.DrawLine(viewport.Left, y, viewport.Right, y, majorPaint);
    }
}

/// <summary>
/// Ruler overlay for the canvas edges.
/// </summary>
public sealed class RulerSettings
{
    public bool Visible { get; set; } = true;
    public float Width { get; set; } = 20f; // ruler thickness in screen pixels
    public SKColor Background { get; set; } = new SKColor(0x1A, 0x1A, 0x1A);
    public SKColor TickColor { get; set; } = new SKColor(0x88, 0x88, 0x88);
    public SKColor TextColor { get; set; } = new SKColor(0x66, 0x66, 0x66);
    public float TickInterval { get; set; } = 50f; // canvas pixels

    public void RenderHorizontal(SKCanvas canvas, float canvasWidth, float offsetX, float zoom, float screenY)
    {
        if (!Visible) return;
        using var bgPaint = new SKPaint { Color = Background };
        canvas.DrawRect(0, screenY, canvasWidth, Width, bgPaint);

        using var tickPaint = new SKPaint { Color = TickColor, StrokeWidth = 1 };
        using var textPaint = new SKPaint { Color = TextColor, TextSize = 9, IsAntialias = true };

        float interval = TickInterval;
        while (interval * zoom < 30) interval *= 2;
        while (interval * zoom > 200) interval /= 2;

        float startVal = MathF.Floor(-offsetX / zoom / interval) * interval;
        for (float v = startVal; ; v += interval)
        {
            float screenX = v * zoom + offsetX;
            if (screenX > canvasWidth) break;
            if (screenX < 0) continue;

            canvas.DrawLine(screenX, screenY + Width * 0.6f, screenX, screenY + Width, tickPaint);
            canvas.DrawText(v.ToString("0"), screenX + 2, screenY + Width * 0.5f, textPaint);
        }
    }

    public void RenderVertical(SKCanvas canvas, float canvasHeight, float offsetY, float zoom, float screenX)
    {
        if (!Visible) return;
        using var bgPaint = new SKPaint { Color = Background };
        canvas.DrawRect(screenX, 0, Width, canvasHeight, bgPaint);

        using var tickPaint = new SKPaint { Color = TickColor, StrokeWidth = 1 };
        using var textPaint = new SKPaint { Color = TextColor, TextSize = 9, IsAntialias = true };

        float interval = TickInterval;
        while (interval * zoom < 30) interval *= 2;
        while (interval * zoom > 200) interval /= 2;

        float startVal = MathF.Floor(-offsetY / zoom / interval) * interval;
        for (float v = startVal; ; v += interval)
        {
            float sy = v * zoom + offsetY;
            if (sy > canvasHeight) break;
            if (sy < 0) continue;

            canvas.DrawLine(screenX + Width * 0.6f, sy, screenX + Width, sy, tickPaint);
            canvas.Save();
            canvas.RotateDegrees(-90, screenX + Width * 0.5f, sy);
            canvas.DrawText(v.ToString("0"), screenX + Width * 0.5f, sy - 2, textPaint);
            canvas.Restore();
        }
    }
}

/// <summary>
/// Smart guide snapping — snaps to edges, centers, and spacing of nearby objects.
/// </summary>
public sealed class SmartGuide
{
    public float SnapThreshold { get; set; } = 6f; // pixels
    public bool Enabled { get; set; } = true;
    public SKColor GuideColor { get; set; } = new SKColor(0xFF, 0x00, 0x80, 180);

    private readonly List<(float pos, bool isVertical)> _activeGuides = [];

    public IReadOnlyList<(float pos, bool isVertical)> ActiveGuides => _activeGuides.AsReadOnly();

    /// <summary>
    /// Snap a rectangle to nearby targets. Returns the snapped position and active guides.
    /// </summary>
    public SKPoint SnapRect(SKRect moving, IEnumerable<SKRect> targets)
    {
        _activeGuides.Clear();
        if (!Enabled) return new SKPoint(moving.Left, moving.Top);

        float dx = 0, dy = 0;
        float bestDx = float.MaxValue, bestDy = float.MaxValue;

        float moveCx = moving.MidX, moveCy = moving.MidY;

        foreach (var target in targets)
        {
            // Horizontal snapping (left, center, right)
            TrySnap(moving.Left, target.Left, ref dx, ref bestDx, target.Left, true);
            TrySnap(moving.Left, target.Right, ref dx, ref bestDx, target.Right, true);
            TrySnap(moving.Right, target.Left, ref dx, ref bestDx, target.Left, true);
            TrySnap(moving.Right, target.Right, ref dx, ref bestDx, target.Right, true);
            TrySnap(moveCx, target.MidX, ref dx, ref bestDx, target.MidX, true);

            // Vertical snapping
            TrySnap(moving.Top, target.Top, ref dy, ref bestDy, target.Top, false);
            TrySnap(moving.Top, target.Bottom, ref dy, ref bestDy, target.Bottom, false);
            TrySnap(moving.Bottom, target.Top, ref dy, ref bestDy, target.Top, false);
            TrySnap(moving.Bottom, target.Bottom, ref dy, ref bestDy, target.Bottom, false);
            TrySnap(moveCy, target.MidY, ref dy, ref bestDy, target.MidY, false);
        }

        return new SKPoint(moving.Left + dx, moving.Top + dy);
    }

    private void TrySnap(float movingEdge, float targetEdge, ref float delta, ref float bestDist, float guidePos, bool isVertical)
    {
        float dist = MathF.Abs(movingEdge - targetEdge);
        if (dist < SnapThreshold && dist < bestDist)
        {
            bestDist = dist;
            delta = targetEdge - movingEdge;
            _activeGuides.Add((guidePos, isVertical));
        }
    }

    public void RenderGuides(SKCanvas canvas, SKRect viewport)
    {
        if (_activeGuides.Count == 0) return;
        using var paint = new SKPaint { Color = GuideColor, StrokeWidth = 1, PathEffect = SKPathEffect.CreateDash([4, 4], 0) };

        foreach (var (pos, isVertical) in _activeGuides)
        {
            if (isVertical)
                canvas.DrawLine(pos, viewport.Top, pos, viewport.Bottom, paint);
            else
                canvas.DrawLine(viewport.Left, pos, viewport.Right, pos, paint);
        }
    }
}

/// <summary>
/// Constraint / Auto-layout engine for responsive scaling.
/// </summary>
public sealed class ConstraintEngine
{
    public enum Anchor { Left, Right, Top, Bottom, CenterH, CenterV }

    public struct Constraint
    {
        public string LayerId { get; set; }
        public Anchor Horizontal { get; set; }
        public Anchor Vertical { get; set; }
        public bool ScaleHorizontal { get; set; }
        public bool ScaleVertical { get; set; }
        public float LeftMargin { get; set; }
        public float RightMargin { get; set; }
        public float TopMargin { get; set; }
        public float BottomMargin { get; set; }
    }

    private readonly Dictionary<string, Constraint> _constraints = [];

    public void SetConstraint(string layerId, Constraint constraint)
    {
        constraint.LayerId = layerId;
        _constraints[layerId] = constraint;
    }

    public Constraint? GetConstraint(string layerId) =>
        _constraints.TryGetValue(layerId, out var c) ? c : null;

    public void RemoveConstraint(string layerId) => _constraints.Remove(layerId);

    /// <summary>
    /// Recalculate positions when parent frame resizes.
    /// </summary>
    public SKRect ApplyConstraint(Constraint constraint, SKRect parentOld, SKRect parentNew, SKRect elementOld)
    {
        float x = elementOld.Left, y = elementOld.Top, w = elementOld.Width, h = elementOld.Height;
        float dw = parentNew.Width - parentOld.Width;
        float dh = parentNew.Height - parentOld.Height;

        // Horizontal
        if (constraint.ScaleHorizontal)
            w += dw;
        else if (constraint.Horizontal == Anchor.Right)
            x += dw;
        else if (constraint.Horizontal == Anchor.CenterH)
            x += dw / 2;

        // Vertical
        if (constraint.ScaleVertical)
            h += dh;
        else if (constraint.Vertical == Anchor.Bottom)
            y += dh;
        else if (constraint.Vertical == Anchor.CenterV)
            y += dh / 2;

        return new SKRect(x, y, x + w, y + h);
    }
}

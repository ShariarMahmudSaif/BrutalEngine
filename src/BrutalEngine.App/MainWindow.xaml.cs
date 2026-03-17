using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using SkiaSharp.Views.WPF;
using BrutalEngine.App.ViewModels;
using BrutalEngine.Core.Tools;

namespace BrutalEngine.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private bool _isPanning;
    private Point _panStart;
    private float _panStartX, _panStartY;

    // Selection / Crop dragging state
    private bool _isDraggingSelection;
    private bool _isDraggingCrop;
    private SKPoint _dragStartImage;
    private SKPoint _dragCurrentImage;

    public MainWindow()
    {
        InitializeComponent();
        _vm = new MainViewModel();
        DataContext = _vm;

        _vm.RequestRender += () => SkiaCanvas.InvalidateVisual();

        Closed += (_, _) => _vm.Dispose();

        // Crop apply/cancel via keyboard
        KeyDown += OnWindowKeyDown;
    }

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Return && _vm.IsCropActive)
        {
            if (_vm.ApplyCropCommand.CanExecute(null))
                _vm.ApplyCropCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (_vm.IsCropActive)
            {
                _vm.CancelCropCommand.Execute(null);
                e.Handled = true;
            }
            else if (_vm.IsSelectionActive)
            {
                _vm.ClearSelectionCommand.Execute(null);
                e.Handled = true;
            }
        }
        else if (e.Key == Key.Delete && _vm.IsSelectionActive)
        {
            _vm.ClearSelectionCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void OnPaintSurface(object sender, SKPaintSurfaceEventArgs e)
    {
        var canvas = e.Surface.Canvas;
        var info = e.Info;

        _vm.Renderer.RenderToCanvas(canvas, _vm.CurrentBitmap, info.Width, info.Height);

        if (_vm.CurrentBitmap is not null)
            _vm.Renderer.RenderPixelGrid(canvas, _vm.CurrentBitmap, info.Width, info.Height);

        // Render grid overlay
        if (_vm.Grid.Visible)
            _vm.Grid.Render(canvas, new SKRect(0, 0, info.Width, info.Height), _vm.Renderer.Zoom);

        // Render rulers
        if (_vm.Rulers.Visible)
        {
            _vm.Rulers.RenderHorizontal(canvas, info.Width, _vm.Renderer.PanX, _vm.Renderer.Zoom, 0);
            _vm.Rulers.RenderVertical(canvas, info.Height, _vm.Renderer.PanY, _vm.Renderer.Zoom, 0);
        }

        // Render selection overlay
        if (_vm.SelectionRect is { } selRect)
            DrawSelectionOverlay(canvas, selRect, info.Width, info.Height);

        // Render crop overlay
        if (_vm.CropRect is { } cropRect)
            DrawCropOverlay(canvas, cropRect, info.Width, info.Height);

        // Render in-progress drag
        if ((_isDraggingSelection || _isDraggingCrop) && _vm.CurrentBitmap is not null)
        {
            var rect = MakeRect(_dragStartImage, _dragCurrentImage);
            if (_isDraggingSelection)
                DrawSelectionOverlay(canvas, rect, info.Width, info.Height);
            else
                DrawCropOverlay(canvas, rect, info.Width, info.Height);
        }
    }

    private void DrawSelectionOverlay(SKCanvas canvas, SKRect imgRect, int cw, int ch)
    {
        var screenRect = ImageRectToScreen(imgRect, cw, ch);

        // Marching ants dashed border
        using var dashPaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0xCC),
            StrokeWidth = 1.5f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
            PathEffect = SKPathEffect.CreateDash([6f, 4f], (float)(DateTime.Now.Millisecond / 50.0)),
        };
        canvas.DrawRect(screenRect, dashPaint);

        // Black inner border for contrast
        using var innerPaint = new SKPaint
        {
            Color = new SKColor(0x00, 0x00, 0x00, 0x88),
            StrokeWidth = 1f,
            Style = SKPaintStyle.Stroke,
        };
        canvas.DrawRect(screenRect, innerPaint);

        // Size label
        DrawRectLabel(canvas, screenRect, $"{(int)imgRect.Width} x {(int)imgRect.Height}");
    }

    private void DrawCropOverlay(SKCanvas canvas, SKRect imgRect, int cw, int ch)
    {
        var screenRect = ImageRectToScreen(imgRect, cw, ch);

        // Dim everything outside crop area
        using var dimPaint = new SKPaint
        {
            Color = new SKColor(0x00, 0x00, 0x00, 0xA0),
            Style = SKPaintStyle.Fill,
        };
        // Top
        canvas.DrawRect(new SKRect(0, 0, cw, screenRect.Top), dimPaint);
        // Bottom
        canvas.DrawRect(new SKRect(0, screenRect.Bottom, cw, ch), dimPaint);
        // Left
        canvas.DrawRect(new SKRect(0, screenRect.Top, screenRect.Left, screenRect.Bottom), dimPaint);
        // Right
        canvas.DrawRect(new SKRect(screenRect.Right, screenRect.Top, cw, screenRect.Bottom), dimPaint);

        // Crop border
        using var cropBorder = new SKPaint
        {
            Color = new SKColor(0xFF, 0x6B, 0x00, 0xFF),
            StrokeWidth = 2f,
            Style = SKPaintStyle.Stroke,
            IsAntialias = true,
        };
        canvas.DrawRect(screenRect, cropBorder);

        // Rule of thirds grid
        using var gridPaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0xFF, 0xFF, 0x40),
            StrokeWidth = 0.5f,
            Style = SKPaintStyle.Stroke,
        };
        float w3 = screenRect.Width / 3f, h3 = screenRect.Height / 3f;
        for (int i = 1; i < 3; i++)
        {
            canvas.DrawLine(screenRect.Left + w3 * i, screenRect.Top, screenRect.Left + w3 * i, screenRect.Bottom, gridPaint);
            canvas.DrawLine(screenRect.Left, screenRect.Top + h3 * i, screenRect.Right, screenRect.Top + h3 * i, gridPaint);
        }

        // Corner handles
        DrawCornerHandles(canvas, screenRect);

        // Size label
        DrawRectLabel(canvas, screenRect, $"CROP {(int)imgRect.Width} x {(int)imgRect.Height} — ENTER/ESC");
    }

    private static void DrawCornerHandles(SKCanvas canvas, SKRect r)
    {
        using var handlePaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0x6B, 0x00),
            Style = SKPaintStyle.Fill,
        };
        float s = 5;
        canvas.DrawRect(new SKRect(r.Left - s, r.Top - s, r.Left + s, r.Top + s), handlePaint);
        canvas.DrawRect(new SKRect(r.Right - s, r.Top - s, r.Right + s, r.Top + s), handlePaint);
        canvas.DrawRect(new SKRect(r.Left - s, r.Bottom - s, r.Left + s, r.Bottom + s), handlePaint);
        canvas.DrawRect(new SKRect(r.Right - s, r.Bottom - s, r.Right + s, r.Bottom + s), handlePaint);
    }

    private static void DrawRectLabel(SKCanvas canvas, SKRect r, string text)
    {
        using var labelBg = new SKPaint { Color = new SKColor(0x00, 0x00, 0x00, 0xCC), Style = SKPaintStyle.Fill };
        using var labelPaint = new SKPaint
        {
            Color = new SKColor(0xFF, 0x6B, 0x00),
            TextSize = 12,
            IsAntialias = true,
            Typeface = SKTypeface.FromFamilyName("Consolas", SKFontStyle.Bold),
        };
        float tw = labelPaint.MeasureText(text);
        float lx = r.MidX - tw / 2 - 4;
        float ly = r.Bottom + 4;
        canvas.DrawRect(new SKRect(lx, ly, lx + tw + 8, ly + 18), labelBg);
        canvas.DrawText(text, lx + 4, ly + 14, labelPaint);
    }

    private SKRect ImageRectToScreen(SKRect imgRect, int cw, int ch)
    {
        var bmp = _vm.CurrentBitmap;
        if (bmp is null) return imgRect;
        float z = _vm.Renderer.Zoom;
        float ox = cw / 2f + _vm.Renderer.PanX - bmp.Width / 2f * z;
        float oy = ch / 2f + _vm.Renderer.PanY - bmp.Height / 2f * z;
        return new SKRect(
            ox + imgRect.Left * z, oy + imgRect.Top * z,
            ox + imgRect.Right * z, oy + imgRect.Bottom * z);
    }

    private static SKRect MakeRect(SKPoint a, SKPoint b)
    {
        float l = Math.Min(a.X, b.X), t = Math.Min(a.Y, b.Y);
        float r = Math.Max(a.X, b.X), bt = Math.Max(a.Y, b.Y);
        return new SKRect(l, t, r, bt);
    }

    private void OnCanvasMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (e.Delta > 0)
            _vm.Renderer.ZoomIn();
        else
            _vm.Renderer.ZoomOut();

        SkiaCanvas.InvalidateVisual();
    }

    private void OnCanvasMouseDown(object sender, MouseButtonEventArgs e)
    {
        // Pan: middle mouse or space+left
        if (e.MiddleButton == MouseButtonState.Pressed ||
            (e.LeftButton == MouseButtonState.Pressed && Keyboard.IsKeyDown(Key.Space)))
        {
            _isPanning = true;
            _panStart = e.GetPosition(SkiaCanvas);
            _panStartX = _vm.Renderer.PanX;
            _panStartY = _vm.Renderer.PanY;
            SkiaCanvas.CaptureMouse();
            return;
        }

        // Selection / Crop drag with left button
        if (e.LeftButton == MouseButtonState.Pressed && _vm.CurrentBitmap is not null)
        {
            var activeTool = _vm.Tools.ActiveTool;
            if (activeTool == ToolType.Marquee || activeTool == ToolType.Crop)
            {
                var pos = e.GetPosition(SkiaCanvas);
                var size = SkiaCanvas.RenderSize;
                _dragStartImage = _vm.ScreenToImage(pos.X, pos.Y, (int)size.Width, (int)size.Height);
                _dragCurrentImage = _dragStartImage;

                if (activeTool == ToolType.Marquee)
                    _isDraggingSelection = true;
                else
                    _isDraggingCrop = true;

                SkiaCanvas.CaptureMouse();
            }
        }
    }

    private void OnCanvasMouseMove(object sender, MouseEventArgs e)
    {
        if (_isPanning)
        {
            var pos = e.GetPosition(SkiaCanvas);
            _vm.Renderer.PanX = _panStartX + (float)(pos.X - _panStart.X);
            _vm.Renderer.PanY = _panStartY + (float)(pos.Y - _panStart.Y);
            SkiaCanvas.InvalidateVisual();
            return;
        }

        if ((_isDraggingSelection || _isDraggingCrop) && _vm.CurrentBitmap is not null)
        {
            var pos = e.GetPosition(SkiaCanvas);
            var size = SkiaCanvas.RenderSize;
            _dragCurrentImage = _vm.ScreenToImage(pos.X, pos.Y, (int)size.Width, (int)size.Height);
            SkiaCanvas.InvalidateVisual();

            var rect = MakeRect(_dragStartImage, _dragCurrentImage);
            _vm.StatusText = _isDraggingCrop
                ? $"CROP // {(int)rect.Width} x {(int)rect.Height} px"
                : $"SELECT // {(int)rect.Width} x {(int)rect.Height} px";
        }

        // Update cursor based on tool
        UpdateCursor();
    }

    private void OnCanvasMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            SkiaCanvas.ReleaseMouseCapture();
            return;
        }

        if (_isDraggingSelection)
        {
            _isDraggingSelection = false;
            SkiaCanvas.ReleaseMouseCapture();
            var rect = MakeRect(_dragStartImage, _dragCurrentImage);
            if (rect.Width > 2 && rect.Height > 2)
                _vm.SetSelectionFromCanvas(rect);
            return;
        }

        if (_isDraggingCrop)
        {
            _isDraggingCrop = false;
            SkiaCanvas.ReleaseMouseCapture();
            var rect = MakeRect(_dragStartImage, _dragCurrentImage);
            if (rect.Width > 2 && rect.Height > 2)
                _vm.SetCropFromCanvas(rect);
        }
    }

    private void UpdateCursor()
    {
        var tool = _vm.Tools.ActiveTool;
        SkiaCanvas.Cursor = tool switch
        {
            ToolType.Hand => Cursors.ScrollAll,
            ToolType.Zoom => Cursors.SizeNS,
            ToolType.Move => Cursors.SizeAll,
            ToolType.Marquee or ToolType.Crop => Cursors.Cross,
            ToolType.Lasso or ToolType.ScissorCut => Cursors.Cross,
            ToolType.Pen or ToolType.Pencil or ToolType.Brush => Cursors.Pen,
            ToolType.Eyedropper => Cursors.Cross,
            ToolType.PaintBucket => Cursors.Hand,
            _ => Cursors.Arrow,
        };
    }

    private void OnFilterButtonClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string filterName)
        {
            _vm.SelectedFilter = filterName;
            if (_vm.ApplyFilterCommand.CanExecute(null))
                _vm.ApplyFilterCommand.Execute(null);
        }
    }

    private void OnGridToggle(object sender, RoutedEventArgs e)
    {
        if (_vm.ToggleGridCommand.CanExecute(null))
            _vm.ToggleGridCommand.Execute(null);
    }

    private void OnRulerToggle(object sender, RoutedEventArgs e)
    {
        if (_vm.ToggleRulersCommand.CanExecute(null))
            _vm.ToggleRulersCommand.Execute(null);
    }

    private void OnSnapToggle(object sender, RoutedEventArgs e)
    {
        if (_vm.ToggleSnapCommand.CanExecute(null))
            _vm.ToggleSnapCommand.Execute(null);
    }
}

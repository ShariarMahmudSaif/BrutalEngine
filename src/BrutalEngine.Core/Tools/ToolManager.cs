// ▮ BRUTAL ENGINE — Tool State System (Feature Bar)
// Copyright (c) 2026 IGNACIO. MIT License.

namespace BrutalEngine.Core.Tools;

public enum ToolType
{
    // Selection
    Move,
    Marquee,
    Lasso,
    MagicWand,

    // Drawing
    Pen,
    Pencil,
    Brush,
    ShapeBuilder,

    // Text
    TextHorizontal,
    TextVertical,
    TextBox,

    // Transform
    Scale,
    Rotate,
    Skew,
    Warp,

    // Cutting
    Slice,
    Crop,
    ScissorCut,

    // Color
    Eyedropper,
    PaintBucket,
    Gradient,

    // Navigation
    Zoom,
    Hand,

    // Forensic
    Measure,
    Annotate,
}

public enum ToolCategory
{
    Selection,
    Drawing,
    Text,
    Transform,
    Cutting,
    Filter,
    Color,
    Navigation,
    Utility,
    Forensic,
}

/// <summary>
/// A tool definition with icon, shortcut, and cursor info.
/// </summary>
public sealed class ToolDefinition
{
    public ToolType Type { get; set; }
    public string Name { get; set; } = "";
    public string Icon { get; set; } = ""; // Unicode icon or path
    public string Shortcut { get; set; } = "";
    public ToolCategory Category { get; set; }
    public string Tooltip { get; set; } = "";
}

/// <summary>
/// Manages the active tool state and available tools for the feature bar.
/// </summary>
public sealed class ToolManager
{
    private readonly List<ToolDefinition> _tools = [];
    private ToolType _activeTool = ToolType.Move;
    private ToolType _previousTool = ToolType.Move;

    public ToolType ActiveTool => _activeTool;
    public ToolType PreviousTool => _previousTool;
    public IReadOnlyList<ToolDefinition> Tools => _tools.AsReadOnly();

    public event Action<ToolType, ToolType>? ToolChanged; // (oldTool, newTool)

    public ToolManager()
    {
        LoadDefaultTools();
    }

    public void SetActiveTool(ToolType tool)
    {
        if (tool == _activeTool) return;
        _previousTool = _activeTool;
        _activeTool = tool;
        ToolChanged?.Invoke(_previousTool, _activeTool);
    }

    public void SwapToPrevious() => SetActiveTool(_previousTool);

    public ToolDefinition? GetDefinition(ToolType type) => _tools.FirstOrDefault(t => t.Type == type);

    public IEnumerable<ToolDefinition> GetByCategory(ToolCategory category) =>
        _tools.Where(t => t.Category == category);

    private void LoadDefaultTools()
    {
        _tools.AddRange(new[]
        {
            // Selection
            new ToolDefinition { Type = ToolType.Move, Name = "Move", Icon = "⊞", Shortcut = "V", Category = ToolCategory.Selection, Tooltip = "Move / Select objects [V]" },
            new ToolDefinition { Type = ToolType.Marquee, Name = "Marquee", Icon = "▢", Shortcut = "M", Category = ToolCategory.Selection, Tooltip = "Rectangular selection [M]" },
            new ToolDefinition { Type = ToolType.Lasso, Name = "Lasso", Icon = "◠", Shortcut = "L", Category = ToolCategory.Selection, Tooltip = "Freehand selection [L]" },
            new ToolDefinition { Type = ToolType.MagicWand, Name = "Magic Wand", Icon = "✦", Shortcut = "W", Category = ToolCategory.Selection, Tooltip = "Color-based selection [W]" },

            // Drawing
            new ToolDefinition { Type = ToolType.Pen, Name = "Pen", Icon = "✒", Shortcut = "P", Category = ToolCategory.Drawing, Tooltip = "Pen tool — bezier paths [P]" },
            new ToolDefinition { Type = ToolType.Pencil, Name = "Pencil", Icon = "✎", Shortcut = "N", Category = ToolCategory.Drawing, Tooltip = "Pencil — freehand draw [N]" },
            new ToolDefinition { Type = ToolType.Brush, Name = "Brush", Icon = "🖌", Shortcut = "B", Category = ToolCategory.Drawing, Tooltip = "Brush tool [B]" },
            new ToolDefinition { Type = ToolType.ShapeBuilder, Name = "Shape", Icon = "⬠", Shortcut = "U", Category = ToolCategory.Drawing, Tooltip = "Shape builder [U]" },

            // Text
            new ToolDefinition { Type = ToolType.TextHorizontal, Name = "Text", Icon = "T", Shortcut = "T", Category = ToolCategory.Text, Tooltip = "Horizontal text [T]" },
            new ToolDefinition { Type = ToolType.TextVertical, Name = "Vertical Text", Icon = "T↕", Shortcut = "", Category = ToolCategory.Text, Tooltip = "Vertical text" },
            new ToolDefinition { Type = ToolType.TextBox, Name = "Text Box", Icon = "▤", Shortcut = "", Category = ToolCategory.Text, Tooltip = "Text in box" },

            // Transform
            new ToolDefinition { Type = ToolType.Scale, Name = "Scale", Icon = "⤡", Shortcut = "S", Category = ToolCategory.Transform, Tooltip = "Scale [S]" },
            new ToolDefinition { Type = ToolType.Rotate, Name = "Rotate", Icon = "↻", Shortcut = "R", Category = ToolCategory.Transform, Tooltip = "Rotate [R]" },
            new ToolDefinition { Type = ToolType.Skew, Name = "Skew", Icon = "◇", Shortcut = "", Category = ToolCategory.Transform, Tooltip = "Skew transform" },
            new ToolDefinition { Type = ToolType.Warp, Name = "Warp", Icon = "〰", Shortcut = "", Category = ToolCategory.Transform, Tooltip = "Warp transform" },

            // Cutting
            new ToolDefinition { Type = ToolType.Slice, Name = "Slice", Icon = "⊟", Shortcut = "", Category = ToolCategory.Cutting, Tooltip = "Slice for export" },
            new ToolDefinition { Type = ToolType.Crop, Name = "Crop", Icon = "⬚", Shortcut = "C", Category = ToolCategory.Cutting, Tooltip = "Crop [C]" },
            new ToolDefinition { Type = ToolType.ScissorCut, Name = "Scissors", Icon = "✂", Shortcut = "", Category = ToolCategory.Cutting, Tooltip = "Path cut" },

            // Color
            new ToolDefinition { Type = ToolType.Eyedropper, Name = "Eyedropper", Icon = "💧", Shortcut = "I", Category = ToolCategory.Color, Tooltip = "Pick color [I]" },
            new ToolDefinition { Type = ToolType.PaintBucket, Name = "Fill", Icon = "🪣", Shortcut = "G", Category = ToolCategory.Color, Tooltip = "Fill [G]" },
            new ToolDefinition { Type = ToolType.Gradient, Name = "Gradient", Icon = "▓", Shortcut = "", Category = ToolCategory.Color, Tooltip = "Gradient fill" },

            // Navigation
            new ToolDefinition { Type = ToolType.Zoom, Name = "Zoom", Icon = "🔍", Shortcut = "Z", Category = ToolCategory.Navigation, Tooltip = "Zoom [Z]" },
            new ToolDefinition { Type = ToolType.Hand, Name = "Hand", Icon = "✋", Shortcut = "H", Category = ToolCategory.Navigation, Tooltip = "Pan [H]" },

            // Forensic
            new ToolDefinition { Type = ToolType.Measure, Name = "Measure", Icon = "📏", Shortcut = "", Category = ToolCategory.Forensic, Tooltip = "Measure distance" },
            new ToolDefinition { Type = ToolType.Annotate, Name = "Annotate", Icon = "📝", Shortcut = "", Category = ToolCategory.Forensic, Tooltip = "Add annotation" },
        });
    }
}

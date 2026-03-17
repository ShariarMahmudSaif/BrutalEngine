// ▮ BRUTAL ENGINE — Typography & Global Style System
// Copyright (c) 2026 IGNACIO. MIT License.

using SkiaSharp;

namespace BrutalEngine.Core.Styles;

/// <summary>
/// Text style definition with full typography controls.
/// </summary>
public sealed class TextStyle
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Default";
    public string FontFamily { get; set; } = "Consolas";
    public float FontSize { get; set; } = 16;
    public SKFontStyleWeight Weight { get; set; } = SKFontStyleWeight.Normal;
    public SKFontStyleSlant Slant { get; set; } = SKFontStyleSlant.Upright;
    public float LetterSpacing { get; set; } // Kerning
    public float LineHeight { get; set; } = 1.4f;
    public float ParagraphSpacing { get; set; }
    public SKColor Color { get; set; } = SKColors.White;
    public SKTextAlign Alignment { get; set; } = SKTextAlign.Left;
    public bool Underline { get; set; }
    public bool Strikethrough { get; set; }
    public bool AllCaps { get; set; }

    public SKPaint ToPaint() => new()
    {
        Color = Color,
        TextSize = FontSize,
        IsAntialias = true,
        Typeface = SKTypeface.FromFamilyName(FontFamily,
            (int)Weight, (int)SKFontStyleWidth.Normal, Slant),
        TextAlign = Alignment,
    };

    public TextStyle Clone() => new()
    {
        Id = Guid.NewGuid().ToString("N")[..8],
        Name = Name + " Copy",
        FontFamily = FontFamily,
        FontSize = FontSize,
        Weight = Weight,
        Slant = Slant,
        LetterSpacing = LetterSpacing,
        LineHeight = LineHeight,
        ParagraphSpacing = ParagraphSpacing,
        Color = Color,
        Alignment = Alignment,
        Underline = Underline,
        Strikethrough = Strikethrough,
        AllCaps = AllCaps,
    };
}

/// <summary>
/// Global color style for design systems.
/// </summary>
public sealed class ColorStyle
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Primary";
    public SKColor Color { get; set; } = SKColors.White;
}

/// <summary>
/// Global effect style (shadow, blur, etc.)
/// </summary>
public sealed class EffectStyle
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "Shadow";
    public EffectType Type { get; set; } = EffectType.DropShadow;
    public float OffsetX { get; set; }
    public float OffsetY { get; set; } = 4;
    public float BlurRadius { get; set; } = 8;
    public SKColor Color { get; set; } = new SKColor(0, 0, 0, 128);
}

public enum EffectType
{
    DropShadow,
    InnerShadow,
    LayerBlur,
    BackgroundBlur,
}

/// <summary>
/// Global style registry with inheritance.
/// Local overrides are stored per-layer; unoverridden properties cascade from globals.
/// </summary>
public sealed class StyleRegistry
{
    private readonly List<TextStyle> _textStyles = [];
    private readonly List<ColorStyle> _colorStyles = [];
    private readonly List<EffectStyle> _effectStyles = [];

    public IReadOnlyList<TextStyle> TextStyles => _textStyles.AsReadOnly();
    public IReadOnlyList<ColorStyle> ColorStyles => _colorStyles.AsReadOnly();
    public IReadOnlyList<EffectStyle> EffectStyles => _effectStyles.AsReadOnly();

    public TextStyle AddTextStyle(string name) { var s = new TextStyle { Name = name }; _textStyles.Add(s); return s; }
    public ColorStyle AddColorStyle(string name, SKColor color) { var s = new ColorStyle { Name = name, Color = color }; _colorStyles.Add(s); return s; }
    public EffectStyle AddEffectStyle(string name) { var s = new EffectStyle { Name = name }; _effectStyles.Add(s); return s; }

    public TextStyle? GetTextStyle(string id) => _textStyles.FirstOrDefault(s => s.Id == id);
    public ColorStyle? GetColorStyle(string id) => _colorStyles.FirstOrDefault(s => s.Id == id);

    public void RemoveTextStyle(string id) => _textStyles.RemoveAll(s => s.Id == id);
    public void RemoveColorStyle(string id) => _colorStyles.RemoveAll(s => s.Id == id);
    public void RemoveEffectStyle(string id) => _effectStyles.RemoveAll(s => s.Id == id);

    // Populate defaults for Brutal theme
    public void LoadBrutalDefaults()
    {
        _colorStyles.AddRange(new[]
        {
            new ColorStyle { Name = "Brutal Orange",  Color = new SKColor(0xFF, 0x6B, 0x00) },
            new ColorStyle { Name = "Brutal Black",   Color = new SKColor(0x0D, 0x0D, 0x0D) },
            new ColorStyle { Name = "Brutal Red",     Color = new SKColor(0xCC, 0x22, 0x00) },
            new ColorStyle { Name = "Brutal Green",   Color = new SKColor(0x33, 0xCC, 0x33) },
            new ColorStyle { Name = "Panel Dark",     Color = new SKColor(0x1A, 0x1A, 0x1A) },
            new ColorStyle { Name = "Text Primary",   Color = new SKColor(0xCC, 0xCC, 0xCC) },
            new ColorStyle { Name = "Text Dim",       Color = new SKColor(0x66, 0x66, 0x66) },
        });

        _textStyles.AddRange(new[]
        {
            new TextStyle { Name = "Heading", FontFamily = "Consolas", FontSize = 14, Weight = SKFontStyleWeight.Bold, AllCaps = true },
            new TextStyle { Name = "Body", FontFamily = "Consolas", FontSize = 12 },
            new TextStyle { Name = "Label", FontFamily = "Consolas", FontSize = 10, Weight = SKFontStyleWeight.Bold, AllCaps = true, Color = new SKColor(0xFF, 0x6B, 0x00) },
            new TextStyle { Name = "Code", FontFamily = "Consolas", FontSize = 11 },
        });
    }

    public void Clear()
    {
        _textStyles.Clear();
        _colorStyles.Clear();
        _effectStyles.Clear();
    }
}

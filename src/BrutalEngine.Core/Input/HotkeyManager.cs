// ▮ BRUTAL ENGINE — Customizable Hotkey System
// Copyright (c) 2026 IGNACIO. MIT License.

using System.Text.Json;

namespace BrutalEngine.Core.Input;

/// <summary>
/// Modifier keys for hotkey bindings.
/// </summary>
[Flags]
public enum HotkeyModifier
{
    None = 0,
    Ctrl = 1,
    Shift = 2,
    Alt = 4,
    CtrlShift = Ctrl | Shift,
    CtrlAlt = Ctrl | Alt,
    CtrlShiftAlt = Ctrl | Shift | Alt,
}

/// <summary>
/// A single hotkey binding mapping a key combo to an action.
/// </summary>
public sealed class HotkeyBinding
{
    public string ActionId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Key { get; set; } = ""; // e.g. "V", "B", "F5", "OemPlus"
    public HotkeyModifier Modifiers { get; set; } = HotkeyModifier.None;
    public string Category { get; set; } = "General";
    public bool IsCustom { get; set; }

    public string Shortcut =>
        (Modifiers.HasFlag(HotkeyModifier.Ctrl) ? "Ctrl+" : "") +
        (Modifiers.HasFlag(HotkeyModifier.Shift) ? "Shift+" : "") +
        (Modifiers.HasFlag(HotkeyModifier.Alt) ? "Alt+" : "") +
        Key;
}

/// <summary>
/// Fully customizable hotkey registry with save/load support.
/// </summary>
public sealed class HotkeyManager
{
    private readonly Dictionary<string, HotkeyBinding> _bindings = [];
    private readonly Dictionary<string, Action> _handlers = [];

    public IReadOnlyDictionary<string, HotkeyBinding> Bindings => _bindings;

    /// <summary>
    /// Register a default hotkey binding.
    /// </summary>
    public void Register(string actionId, string displayName, string key,
        HotkeyModifier modifiers = HotkeyModifier.None, string category = "General")
    {
        _bindings[actionId] = new HotkeyBinding
        {
            ActionId = actionId,
            DisplayName = displayName,
            Key = key,
            Modifiers = modifiers,
            Category = category,
        };
    }

    /// <summary>
    /// Bind an action handler.
    /// </summary>
    public void BindHandler(string actionId, Action handler) => _handlers[actionId] = handler;

    /// <summary>
    /// Rebind a hotkey (user customization).
    /// </summary>
    public void Rebind(string actionId, string newKey, HotkeyModifier newModifiers)
    {
        if (!_bindings.TryGetValue(actionId, out var binding)) return;
        binding.Key = newKey;
        binding.Modifiers = newModifiers;
        binding.IsCustom = true;
    }

    /// <summary>
    /// Process a key press and invoke the matching handler.
    /// Returns true if a handler was found and invoked.
    /// </summary>
    public bool ProcessKey(string key, bool ctrl, bool shift, bool alt)
    {
        var modifiers = HotkeyModifier.None;
        if (ctrl) modifiers |= HotkeyModifier.Ctrl;
        if (shift) modifiers |= HotkeyModifier.Shift;
        if (alt) modifiers |= HotkeyModifier.Alt;

        foreach (var binding in _bindings.Values)
        {
            if (binding.Key.Equals(key, StringComparison.OrdinalIgnoreCase) &&
                binding.Modifiers == modifiers)
            {
                if (_handlers.TryGetValue(binding.ActionId, out var handler))
                {
                    handler.Invoke();
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// Get all bindings grouped by category.
    /// </summary>
    public Dictionary<string, List<HotkeyBinding>> GetByCategory() =>
        _bindings.Values
            .GroupBy(b => b.Category)
            .ToDictionary(g => g.Key, g => g.ToList());

    /// <summary>
    /// Check for conflicts (two actions with same key combo).
    /// </summary>
    public List<(HotkeyBinding a, HotkeyBinding b)> FindConflicts()
    {
        var conflicts = new List<(HotkeyBinding, HotkeyBinding)>();
        var bindings = _bindings.Values.ToList();
        for (int i = 0; i < bindings.Count; i++)
            for (int j = i + 1; j < bindings.Count; j++)
                if (bindings[i].Key == bindings[j].Key && bindings[i].Modifiers == bindings[j].Modifiers)
                    conflicts.Add((bindings[i], bindings[j]));
        return conflicts;
    }

    /// <summary>
    /// Load all defaults for Brutal Engine.
    /// </summary>
    public void LoadDefaults()
    {
        // File
        Register("file.new", "New Project", "N", HotkeyModifier.Ctrl, "File");
        Register("file.open", "Open Image", "O", HotkeyModifier.Ctrl, "File");
        Register("file.save", "Save Sidecar", "S", HotkeyModifier.Ctrl, "File");
        Register("file.export", "Export", "E", HotkeyModifier.Ctrl, "File");

        // Edit
        Register("edit.undo", "Undo", "Z", HotkeyModifier.Ctrl, "Edit");
        Register("edit.redo", "Redo", "Y", HotkeyModifier.Ctrl, "Edit");
        Register("edit.copy", "Copy", "C", HotkeyModifier.Ctrl, "Edit");
        Register("edit.paste", "Paste", "V", HotkeyModifier.Ctrl, "Edit");
        Register("edit.cut", "Cut", "X", HotkeyModifier.Ctrl, "Edit");
        Register("edit.delete", "Delete", "Delete", HotkeyModifier.None, "Edit");
        Register("edit.selectAll", "Select All", "A", HotkeyModifier.Ctrl, "Edit");

        // View
        Register("view.zoomIn", "Zoom In", "OemPlus", HotkeyModifier.Ctrl, "View");
        Register("view.zoomOut", "Zoom Out", "OemMinus", HotkeyModifier.Ctrl, "View");
        Register("view.zoomFit", "Zoom Fit", "D0", HotkeyModifier.Ctrl, "View");
        Register("view.zoomActual", "Zoom 100%", "D1", HotkeyModifier.Ctrl, "View");
        Register("view.toggleGrid", "Toggle Grid", "G", HotkeyModifier.Ctrl, "View");
        Register("view.toggleRulers", "Toggle Rulers", "R", HotkeyModifier.Ctrl, "View");
        Register("view.toggleSnapping", "Toggle Snapping", "OemSemicolon", HotkeyModifier.Ctrl, "View");

        // Tools
        Register("tool.move", "Move Tool", "V", HotkeyModifier.None, "Tools");
        Register("tool.pen", "Pen Tool", "P", HotkeyModifier.None, "Tools");
        Register("tool.brush", "Brush Tool", "B", HotkeyModifier.None, "Tools");
        Register("tool.text", "Text Tool", "T", HotkeyModifier.None, "Tools");
        Register("tool.shape", "Shape Tool", "U", HotkeyModifier.None, "Tools");
        Register("tool.eyedropper", "Eyedropper", "I", HotkeyModifier.None, "Tools");
        Register("tool.crop", "Crop Tool", "C", HotkeyModifier.None, "Tools");
        Register("tool.zoom", "Zoom Tool", "Z", HotkeyModifier.None, "Tools");
        Register("tool.hand", "Hand (Pan)", "H", HotkeyModifier.None, "Tools");
        Register("tool.marquee", "Marquee Select", "M", HotkeyModifier.None, "Tools");
        Register("tool.lasso", "Lasso Select", "L", HotkeyModifier.None, "Tools");

        // Forensic
        Register("forensic.verify", "Verify Integrity", "F5", HotkeyModifier.None, "Forensic");
        Register("forensic.batch", "Batch Process", "F9", HotkeyModifier.None, "Forensic");
    }

    /// <summary>
    /// Save custom bindings to JSON.
    /// </summary>
    public void SaveToFile(string path)
    {
        var customs = _bindings.Values.Where(b => b.IsCustom).ToList();
        var json = JsonSerializer.Serialize(customs, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    /// <summary>
    /// Load custom bindings from JSON (merges with defaults).
    /// </summary>
    public void LoadFromFile(string path)
    {
        if (!File.Exists(path)) return;
        var json = File.ReadAllText(path);
        var customs = JsonSerializer.Deserialize<List<HotkeyBinding>>(json);
        if (customs is null) return;

        foreach (var custom in customs)
        {
            if (_bindings.ContainsKey(custom.ActionId))
            {
                _bindings[custom.ActionId].Key = custom.Key;
                _bindings[custom.ActionId].Modifiers = custom.Modifiers;
                _bindings[custom.ActionId].IsCustom = true;
            }
        }
    }
}

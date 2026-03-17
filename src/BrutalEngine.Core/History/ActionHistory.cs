// ▮ BRUTAL ENGINE — Action History System (Diff-based Undo/Redo)
// Copyright (c) 2026 IGNACIO. MIT License.

namespace BrutalEngine.Core.History;

public enum ActionType
{
    Draw,
    Move,
    Resize,
    Rotate,
    Delete,
    Create,
    FilterApply,
    LayerAdd,
    LayerRemove,
    LayerReorder,
    LayerPropertyChange,
    VectorEdit,
    TextEdit,
    Transform,
    StyleChange,
    GroupAction,
    Import,
    Composite
}

/// <summary>
/// A single action that can be undone/redone. Stores state diffs rather than full snapshots.
/// </summary>
public sealed class HistoryAction
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public ActionType Type { get; set; }
    public string Description { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public string? TargetLayerId { get; set; }

    /// <summary>
    /// State diffs: property name → (oldValue, newValue)
    /// </summary>
    public Dictionary<string, (object? Old, object? New)> Diffs { get; set; } = [];

    /// <summary>
    /// For binary content changes, store compressed old/new data.
    /// </summary>
    public byte[]? OldBinaryData { get; set; }
    public byte[]? NewBinaryData { get; set; }
}

/// <summary>
/// A named snapshot that bookmarks a state for quick return.
/// </summary>
public sealed class HistorySnapshot
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Name { get; set; } = "Snapshot";
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    public int ActionIndex { get; set; } // Position in the action list
    public byte[]? StateData { get; set; } // Serialized full state
}

/// <summary>
/// Full history timeline with diff-based undo/redo, snapshots, and jump-to-state.
/// </summary>
public sealed class ActionHistory
{
    private readonly List<HistoryAction> _actions = [];
    private readonly List<HistorySnapshot> _snapshots = [];
    private int _currentIndex = -1; // Points to last applied action
    private readonly int _maxActions;

    public ActionHistory(int maxActions = 500)
    {
        _maxActions = maxActions;
    }

    public IReadOnlyList<HistoryAction> Actions => _actions.AsReadOnly();
    public IReadOnlyList<HistorySnapshot> Snapshots => _snapshots.AsReadOnly();
    public int CurrentIndex => _currentIndex;
    public bool CanUndo => _currentIndex >= 0;
    public bool CanRedo => _currentIndex < _actions.Count - 1;
    public int UndoCount => _currentIndex + 1;
    public int RedoCount => _actions.Count - _currentIndex - 1;

    public event Action<HistoryAction>? ActionRecorded;
    public event Action<HistoryAction>? ActionUndone;
    public event Action<HistoryAction>? ActionRedone;
    public event Action? HistoryCleared;

    /// <summary>
    /// Records a new action. Clears any redo history beyond current point.
    /// </summary>
    public void Record(HistoryAction action)
    {
        // Trim redo stack
        if (_currentIndex < _actions.Count - 1)
            _actions.RemoveRange(_currentIndex + 1, _actions.Count - _currentIndex - 1);

        // Trim oldest if over limit
        if (_actions.Count >= _maxActions)
        {
            _actions.RemoveAt(0);
            _currentIndex--;
            // Adjust snapshot indices
            foreach (var snap in _snapshots)
                snap.ActionIndex = Math.Max(0, snap.ActionIndex - 1);
            _snapshots.RemoveAll(s => s.ActionIndex < 0);
        }

        _actions.Add(action);
        _currentIndex = _actions.Count - 1;
        ActionRecorded?.Invoke(action);
    }

    /// <summary>
    /// Convenience: record a property change diff.
    /// </summary>
    public void RecordPropertyChange(ActionType type, string description, string? layerId,
        string propertyName, object? oldValue, object? newValue)
    {
        Record(new HistoryAction
        {
            Type = type,
            Description = description,
            TargetLayerId = layerId,
            Diffs = { [propertyName] = (oldValue, newValue) }
        });
    }

    /// <summary>
    /// Returns the action to undo (caller applies the revert).
    /// </summary>
    public HistoryAction? Undo()
    {
        if (!CanUndo) return null;
        var action = _actions[_currentIndex];
        _currentIndex--;
        ActionUndone?.Invoke(action);
        return action;
    }

    /// <summary>
    /// Returns the action to redo (caller applies it).
    /// </summary>
    public HistoryAction? Redo()
    {
        if (!CanRedo) return null;
        _currentIndex++;
        var action = _actions[_currentIndex];
        ActionRedone?.Invoke(action);
        return action;
    }

    /// <summary>
    /// Jump to a specific action index (undo/redo multiple steps).
    /// Returns the list of actions that need to be undone or redone.
    /// </summary>
    public (List<HistoryAction> toUndo, List<HistoryAction> toRedo) JumpTo(int targetIndex)
    {
        targetIndex = Math.Clamp(targetIndex, -1, _actions.Count - 1);
        var toUndo = new List<HistoryAction>();
        var toRedo = new List<HistoryAction>();

        if (targetIndex < _currentIndex)
        {
            for (int i = _currentIndex; i > targetIndex; i--)
                toUndo.Add(_actions[i]);
        }
        else if (targetIndex > _currentIndex)
        {
            for (int i = _currentIndex + 1; i <= targetIndex; i++)
                toRedo.Add(_actions[i]);
        }

        _currentIndex = targetIndex;
        return (toUndo, toRedo);
    }

    /// <summary>
    /// Create a named snapshot at the current position.
    /// </summary>
    public HistorySnapshot CreateSnapshot(string name, byte[]? stateData = null)
    {
        var snapshot = new HistorySnapshot
        {
            Name = name,
            ActionIndex = _currentIndex,
            StateData = stateData,
        };
        _snapshots.Add(snapshot);
        return snapshot;
    }

    public void RemoveSnapshot(string id) => _snapshots.RemoveAll(s => s.Id == id);

    public void Clear()
    {
        _actions.Clear();
        _snapshots.Clear();
        _currentIndex = -1;
        HistoryCleared?.Invoke();
    }
}

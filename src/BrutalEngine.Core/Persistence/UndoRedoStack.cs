using SkiaSharp;

namespace BrutalEngine.Core.Persistence;

/// <summary>
/// Infinite undo/redo stack with bitmap snapshots.
/// Stores rendered bitmaps plus the edit operation metadata.
/// </summary>
public sealed class UndoRedoStack : IDisposable
{
    private readonly List<UndoFrame> _undoStack = [];
    private readonly List<UndoFrame> _redoStack = [];
    private readonly int _maxFrames;

    public UndoRedoStack(int maxFrames = 200)
    {
        _maxFrames = maxFrames;
    }

    public bool CanUndo => _undoStack.Count > 0;
    public bool CanRedo => _redoStack.Count > 0;
    public int UndoCount => _undoStack.Count;
    public int RedoCount => _redoStack.Count;

    public void Push(SKBitmap bitmap, string description)
    {
        // Clone the bitmap so we own it
        var clone = bitmap.Copy();

        // Clear redo stack on new action
        foreach (var frame in _redoStack) frame.Dispose();
        _redoStack.Clear();

        _undoStack.Add(new UndoFrame(clone, description));

        // Evict oldest if over limit
        while (_undoStack.Count > _maxFrames)
        {
            _undoStack[0].Dispose();
            _undoStack.RemoveAt(0);
        }
    }

    public (SKBitmap bitmap, string description)? Undo(SKBitmap currentBitmap, string currentDescription)
    {
        if (_undoStack.Count == 0) return null;

        // Push current to redo
        _redoStack.Add(new UndoFrame(currentBitmap.Copy(), currentDescription));

        var frame = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);

        return (frame.Bitmap, frame.Description);
    }

    public (SKBitmap bitmap, string description)? Redo(SKBitmap currentBitmap, string currentDescription)
    {
        if (_redoStack.Count == 0) return null;

        // Push current to undo
        _undoStack.Add(new UndoFrame(currentBitmap.Copy(), currentDescription));

        var frame = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);

        return (frame.Bitmap, frame.Description);
    }

    public void Clear()
    {
        foreach (var frame in _undoStack) frame.Dispose();
        foreach (var frame in _redoStack) frame.Dispose();
        _undoStack.Clear();
        _redoStack.Clear();
    }

    public void Dispose() => Clear();

    private sealed class UndoFrame(SKBitmap bitmap, string description) : IDisposable
    {
        public SKBitmap Bitmap { get; } = bitmap;
        public string Description { get; } = description;
        public void Dispose() => Bitmap.Dispose();
    }
}

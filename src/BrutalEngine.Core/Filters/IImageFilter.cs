using SkiaSharp;

namespace BrutalEngine.Core.Filters;

/// <summary>
/// Contract for all non-destructive image filters.
/// Filters operate on SKBitmap and return a new bitmap — never mutate input.
/// </summary>
public interface IImageFilter
{
    string Name { get; }
    string Category { get; }
    SKBitmap Apply(SKBitmap source, Dictionary<string, object>? parameters = null);
}

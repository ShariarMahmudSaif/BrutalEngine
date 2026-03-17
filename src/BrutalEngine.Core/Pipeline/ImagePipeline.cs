using System.Security.Cryptography;
using SkiaSharp;
using BrutalEngine.Core.Filters;
using BrutalEngine.Core.IO;
using BrutalEngine.Core.Models;

namespace BrutalEngine.Core.Pipeline;

/// <summary>
/// The main image processing pipeline. Loads images via memory-mapped I/O,
/// applies non-destructive filter chains, and renders the result via SkiaSharp.
/// </summary>
public sealed class ImagePipeline
{
    private readonly Dictionary<string, IImageFilter> _filters = new(StringComparer.OrdinalIgnoreCase);

    public void RegisterFilter(IImageFilter filter)
    {
        _filters[filter.Name] = filter;
    }

    public IReadOnlyDictionary<string, IImageFilter> Filters => _filters;

    /// <summary>
    /// Imports an image — computes SHA-256 hash for forensic integrity and loads metadata.
    /// The raw file is NEVER modified.
    /// </summary>
    public ForensicImage Import(string filePath)
    {
        var fi = new FileInfo(filePath);
        if (!fi.Exists) throw new FileNotFoundException("Image not found.", filePath);

        var hash = ComputeSha256(filePath);
        var info = MemoryMappedImageLoader.LoadInfo(filePath);

        var image = new ForensicImage
        {
            SourcePath = fi.FullName,
            Sha256Hash = hash,
            FileSizeBytes = fi.Length,
            WidthPx = info?.Width ?? 0,
            HeightPx = info?.Height ?? 0,
        };

        return image;
    }

    /// <summary>
    /// Renders the final composite: loads the raw image and replays the full edit chain.
    /// </summary>
    public SKBitmap Render(ForensicImage image)
    {
        var bitmap = MemoryMappedImageLoader.Load(image.SourcePath);

        foreach (var op in image.EditHistory)
        {
            if (_filters.TryGetValue(op.FilterName, out var filter))
            {
                var previous = bitmap;
                bitmap = filter.Apply(bitmap, op.Parameters);
                if (!ReferenceEquals(previous, bitmap))
                    previous.Dispose();
            }
        }

        return bitmap;
    }

    /// <summary>
    /// Renders a low-res preview for the viewport.
    /// </summary>
    public SKBitmap RenderPreview(ForensicImage image, int maxDimension = 2048)
    {
        var bitmap = MemoryMappedImageLoader.LoadThumbnail(image.SourcePath, maxDimension);

        foreach (var op in image.EditHistory)
        {
            if (_filters.TryGetValue(op.FilterName, out var filter))
            {
                var previous = bitmap;
                bitmap = filter.Apply(bitmap, op.Parameters);
                if (!ReferenceEquals(previous, bitmap))
                    previous.Dispose();
            }
        }

        return bitmap;
    }

    /// <summary>
    /// Applies a single filter and appends to the edit history.
    /// Returns the resulting bitmap (caller owns disposal).
    /// </summary>
    public SKBitmap ApplyFilter(SKBitmap current, ForensicImage image, string filterName,
        Dictionary<string, object>? parameters = null, string operatorId = "system")
    {
        if (!_filters.TryGetValue(filterName, out var filter))
            throw new InvalidOperationException($"Unknown filter: {filterName}");

        var result = filter.Apply(current, parameters);

        image.EditHistory.Add(new EditOperation
        {
            FilterName = filterName,
            Parameters = parameters ?? [],
            OperatorId = operatorId,
        });

        return result;
    }

    /// <summary>
    /// Verifies the raw file has not been tampered with.
    /// </summary>
    public bool VerifyIntegrity(ForensicImage image)
    {
        var currentHash = ComputeSha256(image.SourcePath);
        return string.Equals(image.Sha256Hash, currentHash, StringComparison.OrdinalIgnoreCase);
    }

    private static string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash);
    }
}

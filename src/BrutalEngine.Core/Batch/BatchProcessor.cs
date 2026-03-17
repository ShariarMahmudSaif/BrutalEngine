using System.Collections.Concurrent;
using SkiaSharp;
using BrutalEngine.Core.Filters;
using BrutalEngine.Core.Models;
using BrutalEngine.Core.IO;

namespace BrutalEngine.Core.Batch;

/// <summary>
/// Multi-threaded batch processor for 1,000+ image operations.
/// Propagates filter chains across entire image sets.
/// </summary>
public sealed class BatchProcessor
{
    public int MaxParallelism { get; set; } = Environment.ProcessorCount;

    public event Action<int, int, string>? ProgressChanged;

    /// <summary>
    /// Applies a filter chain to all images, saving results to the output directory.
    /// Raw source images are never modified.
    /// </summary>
    public async Task<BatchResult> ProcessAsync(
        IReadOnlyList<string> imagePaths,
        IReadOnlyList<IImageFilter> filters,
        Dictionary<string, object>? filterParams,
        string outputDirectory,
        SKEncodedImageFormat format = SKEncodedImageFormat.Png,
        int quality = 95,
        CancellationToken ct = default)
    {
        Directory.CreateDirectory(outputDirectory);

        var result = new BatchResult { TotalImages = imagePaths.Count };
        var errors = new ConcurrentBag<(string path, string error)>();
        int completed = 0;

        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = MaxParallelism,
            CancellationToken = ct,
        };

        await Parallel.ForEachAsync(imagePaths, options, async (path, token) =>
        {
            try
            {
                token.ThrowIfCancellationRequested();

                var bitmap = MemoryMappedImageLoader.Load(path);

                foreach (var filter in filters)
                {
                    var previous = bitmap;
                    bitmap = filter.Apply(bitmap, filterParams);
                    if (!ReferenceEquals(previous, bitmap))
                        previous.Dispose();
                }

                // Save processed image
                var outputPath = Path.Combine(outputDirectory,
                    Path.GetFileNameWithoutExtension(path) + "_processed" + GetExtension(format));

                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(format, quality);
                using var stream = File.OpenWrite(outputPath);
                data.SaveTo(stream);

                bitmap.Dispose();

                int done = Interlocked.Increment(ref completed);
                ProgressChanged?.Invoke(done, imagePaths.Count, Path.GetFileName(path));
            }
            catch (Exception ex)
            {
                errors.Add((path, ex.Message));
                Interlocked.Increment(ref completed);
            }

            await Task.CompletedTask;
        });

        result.ProcessedCount = completed - errors.Count;
        result.Errors = [.. errors];
        return result;
    }

    private static string GetExtension(SKEncodedImageFormat format) => format switch
    {
        SKEncodedImageFormat.Jpeg => ".jpg",
        SKEncodedImageFormat.Png => ".png",
        SKEncodedImageFormat.Webp => ".webp",
        _ => ".png",
    };
}

public sealed class BatchResult
{
    public int TotalImages { get; set; }
    public int ProcessedCount { get; set; }
    public List<(string path, string error)> Errors { get; set; } = [];
    public bool Success => Errors.Count == 0;
}

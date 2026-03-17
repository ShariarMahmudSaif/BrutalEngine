using System.IO.MemoryMappedFiles;
using SkiaSharp;

namespace BrutalEngine.Core.IO;

/// <summary>
/// Loads images via memory-mapped files for efficient 8K+ image handling.
/// Avoids loading entire files into managed heap — critical for industrial workloads.
/// </summary>
public static class MemoryMappedImageLoader
{
    public static SKBitmap Load(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        if (!fileInfo.Exists)
            throw new FileNotFoundException("Image not found.", filePath);

        using var mmf = MemoryMappedFile.CreateFromFile(filePath, FileMode.Open,
            mapName: null, fileInfo.Length, MemoryMappedFileAccess.Read);
        using var accessor = mmf.CreateViewStream(0, fileInfo.Length, MemoryMappedFileAccess.Read);

        var bitmap = SKBitmap.Decode(accessor);
        if (bitmap is null)
            throw new InvalidOperationException($"Failed to decode image: {filePath}");

        return bitmap;
    }

    /// <summary>
    /// Loads only the image info (dimensions, color type) without decoding pixels.
    /// </summary>
    public static SKImageInfo? LoadInfo(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        using var codec = SKCodec.Create(stream);
        return codec?.Info;
    }

    /// <summary>
    /// Loads a downsampled version for thumbnail / preview.
    /// </summary>
    public static SKBitmap LoadThumbnail(string filePath, int maxDimension = 512)
    {
        using var stream = File.OpenRead(filePath);
        using var codec = SKCodec.Create(stream);
        if (codec is null)
            throw new InvalidOperationException($"Failed to create codec: {filePath}");

        var info = codec.Info;
        float scale = Math.Min((float)maxDimension / info.Width, (float)maxDimension / info.Height);
        scale = Math.Min(scale, 1f);

        var scaledInfo = new SKImageInfo(
            (int)(info.Width * scale),
            (int)(info.Height * scale));

        var bitmap = new SKBitmap(scaledInfo);
        codec.GetPixels(scaledInfo, bitmap.GetPixels());
        return bitmap;
    }
}

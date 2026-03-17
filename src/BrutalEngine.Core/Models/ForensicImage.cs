namespace BrutalEngine.Core.Models;

/// <summary>
/// Represents a forensic image with immutable source and non-destructive edit chain.
/// The raw file is NEVER modified — all edits are stored as JSON sidecars.
/// </summary>
public sealed class ForensicImage
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public required string SourcePath { get; init; }
    public string? SidecarPath { get; init; }
    public DateTime ImportedUtc { get; init; } = DateTime.UtcNow;
    public ImageMetadata Metadata { get; set; } = new();
    public List<EditOperation> EditHistory { get; init; } = [];
    public string Sha256Hash { get; set; } = string.Empty;
    public long FileSizeBytes { get; set; }
    public int WidthPx { get; set; }
    public int HeightPx { get; set; }

    public string GetSidecarPath() =>
        SidecarPath ?? Path.ChangeExtension(SourcePath, ".brutal.json");
}

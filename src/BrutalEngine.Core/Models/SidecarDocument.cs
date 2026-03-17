namespace BrutalEngine.Core.Models;

/// <summary>
/// Wrapper around the JSON sidecar file: preserves the full edit chain
/// and metadata without ever touching the original image bytes.
/// </summary>
public sealed class SidecarDocument
{
    public string Version { get; init; } = "1.0";
    public required string SourceSha256 { get; init; }
    public required string SourcePath { get; init; }
    public DateTime CreatedUtc { get; init; } = DateTime.UtcNow;
    public DateTime ModifiedUtc { get; set; } = DateTime.UtcNow;
    public ImageMetadata Metadata { get; set; } = new();
    public List<EditOperation> Edits { get; init; } = [];
    public List<string> Tags { get; init; } = [];
}

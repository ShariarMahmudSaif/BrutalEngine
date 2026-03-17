namespace BrutalEngine.Core.Models;

/// <summary>
/// A single non-destructive edit operation stored in the JSON sidecar.
/// </summary>
public sealed class EditOperation
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public required string FilterName { get; init; }
    public Dictionary<string, object> Parameters { get; init; } = [];
    public DateTime AppliedUtc { get; init; } = DateTime.UtcNow;
    public string OperatorId { get; set; } = "system";

    /// <summary>Region of interest (null = full image).</summary>
    public RoiRect? Region { get; set; }
}

public sealed class RoiRect
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}

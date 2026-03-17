using System.Text.Json;
using System.Text.Json.Serialization;
using BrutalEngine.Core.Models;

namespace BrutalEngine.Core.Metadata;

/// <summary>
/// Manages JSON sidecar files for forensic images.
/// All edits and metadata are persisted here — raw images are NEVER modified.
/// </summary>
public sealed class JsonSidecarManager
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() },
    };

    public SidecarDocument Load(string sidecarPath)
    {
        if (!File.Exists(sidecarPath))
            throw new FileNotFoundException("Sidecar not found.", sidecarPath);

        var json = File.ReadAllText(sidecarPath);
        return JsonSerializer.Deserialize<SidecarDocument>(json, JsonOpts)
               ?? throw new InvalidOperationException("Failed to deserialize sidecar.");
    }

    public void Save(SidecarDocument doc, string sidecarPath)
    {
        doc.ModifiedUtc = DateTime.UtcNow;
        var json = JsonSerializer.Serialize(doc, JsonOpts);

        // Atomic write: write to temp then rename
        var tempPath = sidecarPath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, sidecarPath, overwrite: true);
    }

    public SidecarDocument CreateFromImage(ForensicImage image)
    {
        return new SidecarDocument
        {
            SourceSha256 = image.Sha256Hash,
            SourcePath = image.SourcePath,
            Metadata = image.Metadata,
            Edits = [.. image.EditHistory],
        };
    }

    /// <summary>
    /// Persists the current state of a ForensicImage to its sidecar.
    /// </summary>
    public void Persist(ForensicImage image)
    {
        var doc = CreateFromImage(image);
        Save(doc, image.GetSidecarPath());
    }

    /// <summary>
    /// Restores edit history and metadata from a sidecar into a ForensicImage.
    /// </summary>
    public void Restore(ForensicImage image)
    {
        var sidecarPath = image.GetSidecarPath();
        if (!File.Exists(sidecarPath)) return;

        var doc = Load(sidecarPath);

        // Verify integrity: sidecar must match the source hash
        if (!string.Equals(doc.SourceSha256, image.Sha256Hash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                $"Sidecar hash mismatch! Sidecar expects {doc.SourceSha256}, image has {image.Sha256Hash}. " +
                "Possible evidence tampering detected.");

        image.Metadata = doc.Metadata;
        image.EditHistory.Clear();
        image.EditHistory.AddRange(doc.Edits);
    }
}

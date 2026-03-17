namespace BrutalEngine.Core.Models;

/// <summary>
/// Immutable metadata extracted from the image file (EXIF, camera, GPS, etc.).
/// </summary>
public sealed class ImageMetadata
{
    public string? CameraModel { get; set; }
    public string? LensInfo { get; set; }
    public DateTime? CapturedUtc { get; set; }
    public double? GpsLatitude { get; set; }
    public double? GpsLongitude { get; set; }
    public double? GpsAltitude { get; set; }
    public int? IsoSpeed { get; set; }
    public string? ExposureTime { get; set; }
    public double? FNumber { get; set; }
    public int? FocalLengthMm { get; set; }
    public string? ColorSpace { get; set; }
    public int? BitDepth { get; set; }
    public int? DpiX { get; set; }
    public int? DpiY { get; set; }
    public Dictionary<string, string> CustomTags { get; init; } = [];
    public string? OperatorNotes { get; set; }
    public string? IncidentId { get; set; }
    public string? FacilityCode { get; set; }
    public string? EquipmentTag { get; set; }
}

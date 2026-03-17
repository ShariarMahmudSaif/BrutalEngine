namespace BrutalEngine.Core.Models;

/// <summary>
/// Audit trail entry — every action is logged immutably.
/// </summary>
public sealed class AuditEntry
{
    public long Id { get; set; }
    public required string OperatorId { get; init; }
    public required string Action { get; init; }
    public required string ImageId { get; init; }
    public string? Details { get; set; }
    public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;
}

namespace BrutalEngine.Core.Models;

/// <summary>
/// Represents an operator / user in the system with role-based access.
/// </summary>
public sealed class Operator
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public required string Name { get; set; }
    public OperatorRole Role { get; set; } = OperatorRole.Engineer;
    public DateTime CreatedUtc { get; init; } = DateTime.UtcNow;
}

public enum OperatorRole
{
    Admin,
    Engineer,
    Auditor
}

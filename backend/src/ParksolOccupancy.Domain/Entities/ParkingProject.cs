namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// Represents an internal parking project operated by the organization.
/// </summary>
public sealed class ParkingProject
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Location { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<ParkingFloor> Floors { get; set; } = new List<ParkingFloor>();
}

namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// Represents a floor or distinct parking area within an internal <see cref="ParkingProject"/>.
/// </summary>
public sealed class ParkingFloor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParkingProjectId { get; set; }
    public ParkingProject? ParkingProject { get; set; }

    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public ICollection<SpaceGroupFloorMapping> SpaceGroupMappings { get; set; } = new List<SpaceGroupFloorMapping>();
    public ICollection<ConcentratorFloorMapping> ConcentratorMappings { get; set; } = new List<ConcentratorFloorMapping>();
}

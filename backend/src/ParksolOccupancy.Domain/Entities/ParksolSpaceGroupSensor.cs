namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// Tracks sensors associated with a Parksol SpaceGroup via GET /spacegroups/{spaceGroupId}/sensordetectors.
/// Used to detect sensor overlap across multiple SpaceGroups so physical spaces are never double-counted.
/// </summary>
public sealed class ParksolSpaceGroupSensor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParksolSpaceGroupEntityId { get; set; }
    public ParksolSpaceGroup? ParksolSpaceGroup { get; set; }

    /// <summary>
    /// Documented SensorDetector.id ("Object identification code").
    /// </summary>
    public int ParksolSensorDetectorId { get; set; }

    /// <summary>
    /// Documented SensorDetector.concetratorId (spelled "concetratorId" in Parksol API v6.8.3).
    /// </summary>
    public int? ConcentratorId { get; set; }

    public string Address { get; set; } = string.Empty;
    public string? LogicalAddress { get; set; }
    public string? Description { get; set; }
    public string SensorMode { get; set; } = string.Empty;
    public string SensorType { get; set; } = string.Empty;
    public bool Active { get; set; }
    public DateTimeOffset LastSyncedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

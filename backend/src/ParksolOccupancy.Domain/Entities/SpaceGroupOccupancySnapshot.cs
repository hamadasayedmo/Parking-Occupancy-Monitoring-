using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// Stores the latest occupancy telemetry for a <see cref="ParksolSpaceGroup"/> from
/// GET /spacegroups/{id}/status and GET /spacegroups/{id}/sensordetectors/status,
/// alongside raw JSON responses for auditing and troubleshooting.
/// </summary>
public sealed class SpaceGroupOccupancySnapshot
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ParksolSpaceGroupEntityId { get; set; }
    public ParksolSpaceGroup? ParksolSpaceGroup { get; set; }

    public DateTimeOffset CapturedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public ParksolDataSourceMode DataSourceMode { get; set; } = ParksolDataSourceMode.Mock;

    // Documented fields from GET /spacegroups/{spaceGroupId}/status (SpaceGroupStatus)
    public bool GroupActive { get; set; }
    public bool Configured { get; set; }
    public bool OnlySystemRead { get; set; }
    public bool ForDeletion { get; set; }
    public int GroupTotalSpaces { get; set; }
    public int GroupFreeSpaces { get; set; }
    public int TotalBufferSpaces { get; set; }
    public int FreeBufferSpaces { get; set; }
    public int? LoopTotalSpaces { get; set; }
    public int? LoopFreeSpaces { get; set; }
    public int? ParkingCount { get; set; }

    // Documented fields from GET /spacegroups/{spaceGroupId}/sensordetectors/status (SpaceGroupSensorDetectorsStatus)
    public bool HasSensorDetectorsStatus { get; set; }
    public int? TotalCount { get; set; }
    public int? FreeCount { get; set; }
    public int? TotalSensorCount { get; set; }
    public int? OccupiedCount { get; set; }
    public int? ReservedCount { get; set; }
    public int? ParkingTimeExceededCount { get; set; }
    public int? TemperatureExceededCount { get; set; }
    public int? FailedCount { get; set; }
    public int? PotentiallyFailedCount { get; set; }
    public int? ClosedCount { get; set; }
    public int? SleepingCount { get; set; }
    public int? EnabledCount { get; set; }
    public int? ActiveCount { get; set; }

    // Verbatim raw API responses preserved for troubleshooting and verification
    public string? RawSpaceGroupJson { get; set; }
    public string? RawSpaceGroupStatusJson { get; set; }
    public string? RawSensorDetectorsStatusJson { get; set; }
}

using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// Represents a SpaceGroup discovered from Parksol's GET /spacegroups endpoint.
/// Parksol SpaceGroups do NOT inherently represent a project or floor; an administrator must
/// explicitly map and confirm each group via <see cref="SpaceGroupFloorMapping"/>.
/// </summary>
public sealed class ParksolSpaceGroup
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Identifies the Parksol server source ("default" for single-server topology; extensible if multi-site servers are introduced).
    /// </summary>
    public string ParksolSourceKey { get; set; } = "default";

    /// <summary>
    /// Documented Parksol SpaceGroup.id (unique integer identifier in Parksol).
    /// </summary>
    public int ParksolSpaceGroupId { get; set; }

    /// <summary>
    /// Documented SpaceGroup.description (informational only; not treated as a reliable identifier).
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Documented SpaceGroup.logicalAddress ("Object logical address on map" - informational hint only).
    /// </summary>
    public string? LogicalAddress { get; set; }

    public ParksolSpaceGroupType SpaceGroupType { get; set; } = ParksolSpaceGroupType.Unknown;
    public bool Active { get; set; }
    public int ReportedTotalSpaces { get; set; }

    public bool? Configured { get; set; }
    public bool? OnlySystemRead { get; set; }
    public bool? ForDeletion { get; set; }

    public ParksolDataSourceMode DataSourceMode { get; set; } = ParksolDataSourceMode.Mock;
    public DateTimeOffset FirstDiscoveredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastSyncedAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public SpaceGroupFloorMapping? Mapping { get; set; }
    public SpaceGroupOccupancySnapshot? LatestSnapshot { get; set; }
    public ICollection<ParksolSpaceGroupSensor> Sensors { get; set; } = new List<ParksolSpaceGroupSensor>();
}

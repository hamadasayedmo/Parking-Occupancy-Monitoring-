using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// A concentrator discovered from the documented GET /concentrators endpoint, plus the latest
/// GET /concentrators/{id}/status reading. At ANB each physical ZC controller is expected (not yet
/// confirmed) to appear as one concentrator; the administrator links it to a floor via <see cref="ConcentratorFloorMapping"/>.
/// </summary>
public sealed class ParksolConcentrator
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string ParksolSourceKey { get; set; } = "default";

    /// <summary>Documented Concentrator.id.</summary>
    public int ParksolConcentratorId { get; set; }

    public string? Description { get; set; }
    public string? LogicalAddress { get; set; }
    public string? IpAddress { get; set; }
    public int? Port { get; set; }
    public string? ConcentratorType { get; set; }

    /// <summary>Documented Concentrator.active from the concentrator list.</summary>
    public bool Active { get; set; }

    /// <summary>False when the latest concentrator list no longer contained this concentrator.</summary>
    public bool ReportedInLatestInventory { get; set; } = true;

    public ParksolDataSourceMode DataSourceMode { get; set; } = ParksolDataSourceMode.Mock;
    public DateTimeOffset FirstDiscoveredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? InventoryReadAtUtc { get; set; }

    /// <summary>Documented ConcentratorStatus.active (null until a status read succeeds).</summary>
    public bool? StatusActive { get; set; }

    /// <summary>Documented ConcentratorStatus.serviceMode.</summary>
    public bool? StatusServiceMode { get; set; }

    /// <summary>Documented ConcentratorStatus.readErrorCount ("if null not readed").</summary>
    public int? StatusReadErrorCount { get; set; }

    /// <summary>Documented ConcentratorStatus.changeTimestamp ("if null not readed").</summary>
    public DateTimeOffset? StatusChangeTimestampUtc { get; set; }

    /// <summary>When our backend last read the status successfully.</summary>
    public DateTimeOffset? StatusReadAtUtc { get; set; }

    /// <summary>Safe error text from the latest failed status read; null when the latest read succeeded.</summary>
    public string? StatusError { get; set; }

    public ConcentratorFloorMapping? Mapping { get; set; }
    public ICollection<ParksolConcentratorSensor> Sensors { get; set; } = new List<ParksolConcentratorSensor>();
}

/// <summary>
/// Sensor inventory entry from GET /concentrators/{id}/sensordetectors. Identity is the pair
/// (concentrator, SensorDetector.id) because the documentation does not state that sensor IDs are
/// unique across concentrators, and sensor addresses restart at 1 on every ZC at ANB.
/// Occupancy flags are deliberately not stored: counts come from Parksol's SpaceGroup aggregates.
/// </summary>
public sealed class ParksolConcentratorSensor
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConcentratorEntityId { get; set; }
    public ParksolConcentrator? Concentrator { get; set; }

    public int ParksolSensorDetectorId { get; set; }
    public string Address { get; set; } = string.Empty;
    public string? LogicalAddress { get; set; }
    public string? Description { get; set; }
    public string SensorType { get; set; } = string.Empty;
    public string SensorMode { get; set; } = string.Empty;
    public bool Active { get; set; }

    /// <summary>Documented SensorDetector.sensorActive ("Sensor active"). Its operational meaning is not defined by Parksol.</summary>
    public bool SensorActive { get; set; }

    public DateTimeOffset LastSyncedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Administrator-managed link between one concentrator (ZC) and one internal floor.
/// Only Confirmed links are used to validate SpaceGroups and to compute controller health per floor.
/// </summary>
public sealed class ConcentratorFloorMapping
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ConcentratorEntityId { get; set; }
    public ParksolConcentrator? Concentrator { get; set; }

    public Guid ParkingFloorId { get; set; }
    public ParkingFloor? ParkingFloor { get; set; }

    public MappingConfirmationStatus Status { get; set; } = MappingConfirmationStatus.PendingConfirmation;
    public string? Notes { get; set; }
    public string ConfiguredBy { get; set; } = "system";
    public DateTimeOffset ConfiguredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? ConfirmedBy { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }
}

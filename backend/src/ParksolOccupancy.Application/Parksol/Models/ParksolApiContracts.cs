using System.Text.Json;
using System.Text.Json.Serialization;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Application.Parksol.Models;

/// <summary>
/// Documented schema: APIResponse (Parksol API v6.8.3)
/// Returned by GET /tests and error/204 responses.
/// </summary>
public sealed record ParksolApiResponseDto
{
    [JsonPropertyName("status")]
    public string Status { get; init; } = string.Empty;

    [JsonPropertyName("message")]
    public string? Message { get; init; }

    [JsonPropertyName("results")]
    public IReadOnlyList<JsonElement>? Results { get; init; }
}

/// <summary>
/// Documented schema: SpaceGroup (Parksol API v6.8.3)
/// Returned by GET /spacegroups and GET /spacegroups/{spaceGroupId}.
/// Required fields in spec: active, id, totalSpaces, type.
/// Optional fields in spec: description, logicalAddress.
/// </summary>
public sealed record ParksolSpaceGroupDto
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("logicalAddress")]
    public string? LogicalAddress { get; init; }

    [JsonPropertyName("active")]
    public bool Active { get; init; }

    /// <summary>
    /// Documented enum values: "SENSORS", "COUNTERS", "CIRCULATION", "CAMERAS"
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; init; } = string.Empty;

    [JsonPropertyName("totalSpaces")]
    public int TotalSpaces { get; init; }

    public ParksolSpaceGroupType ToDomainSpaceGroupType() =>
        Type.Trim().ToUpperInvariant() switch
        {
            "SENSORS" => ParksolSpaceGroupType.Sensors,
            "COUNTERS" => ParksolSpaceGroupType.Counters,
            "CIRCULATION" => ParksolSpaceGroupType.Circulation,
            "CAMERAS" => ParksolSpaceGroupType.Cameras,
            _ => ParksolSpaceGroupType.Unknown
        };
}

/// <summary>
/// Documented schema: SpaceGroupStatus (Parksol API v6.8.3)
/// Returned by GET /spacegroups/{spaceGroupId}/status.
/// Required fields in spec: active, configured, forDeletion, freeBufferSpaces, freeSpaces,
/// id, onlySystemRead, totalBufferSpaces, totalSpaces.
/// Optional fields in spec (used on CIRCULATION groups): loopTotalSpaces, loopFreeSpaces, parkingCount.
/// </summary>
public sealed record ParksolSpaceGroupStatusDto
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("active")]
    public bool Active { get; init; }

    [JsonPropertyName("totalSpaces")]
    public int TotalSpaces { get; init; }

    [JsonPropertyName("totalBufferSpaces")]
    public int TotalBufferSpaces { get; init; }

    [JsonPropertyName("freeSpaces")]
    public int FreeSpaces { get; init; }

    [JsonPropertyName("freeBufferSpaces")]
    public int FreeBufferSpaces { get; init; }

    [JsonPropertyName("loopTotalSpaces")]
    public int? LoopTotalSpaces { get; init; }

    [JsonPropertyName("loopFreeSpaces")]
    public int? LoopFreeSpaces { get; init; }

    [JsonPropertyName("parkingCount")]
    public int? ParkingCount { get; init; }

    [JsonPropertyName("configured")]
    public bool Configured { get; init; }

    [JsonPropertyName("onlySystemRead")]
    public bool OnlySystemRead { get; init; }

    [JsonPropertyName("forDeletion")]
    public bool ForDeletion { get; init; }
}

/// <summary>
/// Documented schema: SpaceGroupSensorDetectorsStatus (Parksol API v6.8.3)
/// Returned by GET /spacegroups/{spaceGroupId}/sensordetectors/status.
/// Required fields in spec: activeCount, closedCount, enabledCount, failedCount, freeCount, id,
/// occupiedCount, parkingTimeExceededCount, potentiallyFailedCount, reservedCount,
/// sleepingCount, temperatureExceededCount, totalCount, totalSensorCount.
/// </summary>
public sealed record ParksolSpaceGroupSensorDetectorsStatusDto
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("totalCount")]
    public int TotalCount { get; init; }

    [JsonPropertyName("freeCount")]
    public int FreeCount { get; init; }

    [JsonPropertyName("totalSensorCount")]
    public int TotalSensorCount { get; init; }

    [JsonPropertyName("occupiedCount")]
    public int OccupiedCount { get; init; }

    [JsonPropertyName("reservedCount")]
    public int ReservedCount { get; init; }

    [JsonPropertyName("parkingTimeExceededCount")]
    public int ParkingTimeExceededCount { get; init; }

    [JsonPropertyName("temperatureExceededCount")]
    public int TemperatureExceededCount { get; init; }

    [JsonPropertyName("failedCount")]
    public int FailedCount { get; init; }

    [JsonPropertyName("potentiallyFailedCount")]
    public int PotentiallyFailedCount { get; init; }

    [JsonPropertyName("closedCount")]
    public int ClosedCount { get; init; }

    [JsonPropertyName("sleepingCount")]
    public int SleepingCount { get; init; }

    [JsonPropertyName("enabledCount")]
    public int EnabledCount { get; init; }

    [JsonPropertyName("activeCount")]
    public int ActiveCount { get; init; }
}

/// <summary>
/// Documented schema: SensorDetector (Parksol API v6.8.3)
/// Returned by GET /spacegroups/{spaceGroupId}/sensordetectors.
/// Note: The field "concetratorId" intentionally matches the exact spelling in Parksol API v6.8.3.
/// </summary>
public sealed record ParksolSensorDetectorDto
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("logicalAddress")]
    public string? LogicalAddress { get; init; }

    [JsonPropertyName("active")]
    public bool Active { get; init; }

    [JsonPropertyName("concetratorId")]
    public int? ConcentratorId { get; init; }

    [JsonPropertyName("address")]
    public string Address { get; init; } = string.Empty;

    [JsonPropertyName("cameraId")]
    public string CameraId { get; init; } = string.Empty;

    [JsonPropertyName("mode")]
    public string Mode { get; init; } = string.Empty;

    [JsonPropertyName("sensorActive")]
    public bool SensorActive { get; init; }

    [JsonPropertyName("type")]
    public string Type { get; init; } = string.Empty;

    [JsonPropertyName("sensorOccupied")]
    public bool SensorOccupied { get; init; }

    [JsonPropertyName("detectorReserved")]
    public bool DetectorReserved { get; init; }
}

/// <summary>
/// Documented schema: Concentrator (Parksol API v6.8.3)
/// Returned by GET /concentrators and GET /concentrators/{concentratorId}.
/// Required fields in spec: active, id, ipAddress, port, type.
/// Whether one Parksol concentrator equals one physical ZC is NOT confirmed by the documentation.
/// </summary>
public sealed record ParksolConcentratorDto
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("description")]
    public string? Description { get; init; }

    [JsonPropertyName("logicalAddress")]
    public string? LogicalAddress { get; init; }

    [JsonPropertyName("active")]
    public bool Active { get; init; }

    [JsonPropertyName("ipAddress")]
    public string? IpAddress { get; init; }

    [JsonPropertyName("port")]
    public int? Port { get; init; }

    /// <summary>
    /// Documented enum values include "ULTRASONIC_SENSORS", "COUNTING", "TOF_SENSORS", "BLE_ULTRASONIC_SENSORS", ...
    /// Kept as a string so unknown future values never break deserialization.
    /// </summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    [JsonPropertyName("locationId")]
    public int? LocationId { get; init; }

    [JsonPropertyName("pboxId")]
    public string? PboxId { get; init; }
}

/// <summary>
/// Documented schema: ConcentratorStatus (Parksol API v6.8.3)
/// Returned by GET /concentrators/{concentratorId}/status.
/// Required fields in spec: active, id, serviceMode.
/// </summary>
public sealed record ParksolConcentratorStatusDto
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("active")]
    public bool Active { get; init; }

    /// <summary>Documented as "Status change timestamp, if null not readed".</summary>
    [JsonPropertyName("changeTimestamp")]
    public DateTimeOffset? ChangeTimestamp { get; init; }

    /// <summary>Documented as "Serial read errors count, if null not readed".</summary>
    [JsonPropertyName("readErrorCount")]
    public int? ReadErrorCount { get; init; }

    [JsonPropertyName("serviceMode")]
    public bool ServiceMode { get; init; }
}

/// <summary>
/// Documented schema: SensorDetectorStatus (Parksol API v6.8.3)
/// Returned by GET /concentrators/{concentratorId}/sensordetectors/{sensorDetectorId}/status (one sensor per call).
/// Only the occupancy- and health-related documented fields are mapped; the application does not poll this
/// endpoint on a schedule until Parksol approves the request volume.
/// </summary>
public sealed record ParksolSensorDetectorStatusDto
{
    [JsonPropertyName("id")]
    public int Id { get; init; }

    [JsonPropertyName("sensorActive")]
    public bool SensorActive { get; init; }

    [JsonPropertyName("detectorActive")]
    public bool DetectorActive { get; init; }

    [JsonPropertyName("sensorChangeTimestamp")]
    public DateTimeOffset? SensorChangeTimestamp { get; init; }

    [JsonPropertyName("detectorChangeTimestamp")]
    public DateTimeOffset? DetectorChangeTimestamp { get; init; }

    [JsonPropertyName("sensorReadErrorCount")]
    public int? SensorReadErrorCount { get; init; }

    [JsonPropertyName("detectorReadErrorCount")]
    public int? DetectorReadErrorCount { get; init; }

    [JsonPropertyName("sensorEnabled")]
    public bool SensorEnabled { get; init; }

    [JsonPropertyName("detectorEnabled")]
    public bool DetectorEnabled { get; init; }

    [JsonPropertyName("sensorOccupied")]
    public bool SensorOccupied { get; init; }

    [JsonPropertyName("detectorOccupied")]
    public bool DetectorOccupied { get; init; }

    [JsonPropertyName("detectorReserved")]
    public bool DetectorReserved { get; init; }

    [JsonPropertyName("potentiallyFailed")]
    public bool PotentiallyFailed { get; init; }

    [JsonPropertyName("sensorFailed")]
    public bool SensorFailed { get; init; }

    [JsonPropertyName("detectorFailed")]
    public bool DetectorFailed { get; init; }

    [JsonPropertyName("closed")]
    public bool Closed { get; init; }

    [JsonPropertyName("sleeping")]
    public bool Sleeping { get; init; }
}

using System.ComponentModel.DataAnnotations;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Models;
using ParksolOccupancy.Domain.Services;

namespace ParksolOccupancy.Application.Contracts;

public sealed record SaveProjectRequest
{
    [Required]
    [StringLength(64, MinimumLength = 1)]
    public string Code { get; init; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }

    [StringLength(300)]
    public string? Location { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed record SaveFloorRequest
{
    [Required]
    [StringLength(64, MinimumLength = 1)]
    public string Code { get; init; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; init; } = string.Empty;

    [StringLength(1000)]
    public string? Description { get; init; }

    public int DisplayOrder { get; init; }

    public bool IsActive { get; init; } = true;
}

public sealed record AssignSpaceGroupMappingRequest
{
    [Required]
    public Guid ParkingFloorId { get; init; }

    public MappingConfirmationStatus Status { get; init; } = MappingConfirmationStatus.PendingConfirmation;

    [StringLength(1000)]
    public string? Notes { get; init; }

    [StringLength(200)]
    public string? ActorName { get; init; }
}

public sealed record UpdateMappingStatusRequest
{
    [Required]
    public MappingConfirmationStatus Status { get; init; }

    [StringLength(1000)]
    public string? Notes { get; init; }

    [StringLength(200)]
    public string? ActorName { get; init; }
}

public sealed record ProjectWithFloorsDto(
    Guid Id,
    string Code,
    string Name,
    string? Description,
    string? Location,
    bool IsActive,
    IReadOnlyList<FloorItemDto> Floors);

public sealed record FloorItemDto(
    Guid Id,
    Guid ParkingProjectId,
    string Code,
    string Name,
    string? Description,
    int DisplayOrder,
    bool IsActive);

public sealed record SpaceGroupMappingAdminInfoDto(
    Guid MappingId,
    Guid ParkingProjectId,
    string ProjectCode,
    string ProjectName,
    Guid ParkingFloorId,
    string FloorCode,
    string FloorName,
    MappingConfirmationStatus Status,
    string? Notes,
    string ConfiguredBy,
    DateTimeOffset ConfiguredAtUtc,
    string? ConfirmedBy,
    DateTimeOffset? ConfirmedAtUtc);

public sealed record DiscoveredSpaceGroupAdminDto(
    Guid SpaceGroupEntityId,
    string ParksolSourceKey,
    int ParksolSpaceGroupId,
    string? Description,
    string? LogicalAddress,
    ParksolSpaceGroupType SpaceGroupType,
    bool Active,
    bool? Configured,
    bool? ForDeletion,
    int ReportedTotalSpaces,
    int DiscoveredSensorCount,
    ParksolDataSourceMode DataSourceMode,
    DateTimeOffset LastSyncedAtUtc,
    SpaceGroupMappingAdminInfoDto? Mapping,
    OccupancyMetrics PreviewOccupancy,
    IReadOnlyList<SensorOverlapConflict> SensorOverlaps,
    SpaceGroupValidationDto? Validation = null);

/// <summary>
/// A discovered Parksol concentrator (expected to be one physical ZC) with its health and floor mapping.
/// </summary>
public sealed record ConcentratorAdminDto(
    Guid ConcentratorEntityId,
    int ParksolConcentratorId,
    string? Description,
    string? LogicalAddress,
    string? IpAddress,
    int? Port,
    string? ConcentratorType,
    bool Active,
    bool ReportedInLatestInventory,
    ControllerHealth Health,
    bool? StatusActive,
    bool? StatusServiceMode,
    int? StatusReadErrorCount,
    DateTimeOffset? StatusChangeTimestampUtc,
    DateTimeOffset? StatusReadAtUtc,
    string? StatusError,
    DateTimeOffset? InventoryReadAtUtc,
    int SensorCount,
    int InactiveSensorCount,
    ParksolDataSourceMode DataSourceMode,
    SpaceGroupMappingAdminInfoDto? Mapping,
    IReadOnlyList<int> SpaceGroupIds);

public sealed record SpaceGroupRawTelemetryDto(
    int ParksolSpaceGroupId,
    ParksolDataSourceMode DataSourceMode,
    DateTimeOffset? CapturedAtUtc,
    string? RawSpaceGroupJson,
    string? RawSpaceGroupStatusJson,
    string? RawSensorDetectorsStatusJson);

public sealed record SyncTriggerResultDto(
    Guid? SyncLogId,
    bool Executed,
    bool WasAlreadyRunning,
    bool Succeeded,
    ParksolDataSourceMode DataSourceMode,
    int SpaceGroupsProcessed,
    DateTimeOffset? StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string? ErrorMessage);

public sealed record SyncExecutionLogItemDto(
    Guid Id,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    string TriggerSource,
    ParksolDataSourceMode DataSourceMode,
    bool Succeeded,
    int SpaceGroupsProcessed,
    int? HttpStatusCode,
    string? ErrorMessage,
    string? ErrorCategory = null,
    int ConcentratorsProcessed = 0);

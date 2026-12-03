using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Models;

namespace ParksolOccupancy.Application.Contracts;

public sealed record SyncStatusSummaryDto(
    ParksolDataSourceMode DataSourceMode,
    bool IsMockData,
    bool IsConnected,
    string ConnectionStatus,
    int SyncIntervalSeconds,
    bool IsSyncRunning,
    DateTimeOffset? LastSyncAttemptAtUtc,
    DateTimeOffset? LastSuccessfulSyncAtUtc,
    string? LastSyncError,
    string? LastSyncErrorCategory = null);

public sealed record OverallDashboardDto(
    ParksolDataSourceMode DataSourceMode,
    bool IsMockData,
    ReservedSpacePolicy ReservedSpacePolicy,
    SyncStatusSummaryDto SyncStatus,
    OccupancyMetrics OverallOccupancy,
    IReadOnlyList<ProjectOccupancyCardDto> Projects,
    int TotalDiscoveredSpaceGroups,
    int UnmappedSpaceGroupsCount,
    int PendingConfirmationMappingsCount,
    SpaceGroupValidationMode ValidationMode = SpaceGroupValidationMode.RequireConcentratorValidation,
    int TotalDiscoveredConcentrators = 0,
    int UnmappedConcentratorsCount = 0,
    int PendingConcentratorMappingsCount = 0);

public sealed record ProjectOccupancyCardDto(
    Guid ProjectId,
    string Code,
    string Name,
    string? Description,
    string? Location,
    bool IsActive,
    int FloorCount,
    int ConfirmedSpaceGroupCount,
    OccupancyMetrics Occupancy);

public sealed record ProjectDetailOccupancyDto(
    Guid ProjectId,
    string Code,
    string Name,
    string? Description,
    string? Location,
    bool IsActive,
    ParksolDataSourceMode DataSourceMode,
    bool IsMockData,
    ReservedSpacePolicy ReservedSpacePolicy,
    SyncStatusSummaryDto SyncStatus,
    OccupancyMetrics Occupancy,
    IReadOnlyList<FloorOccupancyDto> Floors,
    SpaceGroupValidationMode ValidationMode = SpaceGroupValidationMode.RequireConcentratorValidation,
    FloorControllerSummaryDto? Controllers = null);

public sealed record FloorOccupancyDto(
    Guid FloorId,
    string Code,
    string Name,
    string? Description,
    int DisplayOrder,
    bool IsActive,
    int ConfirmedSpaceGroupCount,
    OccupancyMetrics Occupancy,
    IReadOnlyList<MappedSpaceGroupSummaryDto> SpaceGroups,
    int ExcludedSpaceGroupCount = 0,
    FloorControllerSummaryDto? Controllers = null);

public sealed record MappedSpaceGroupSummaryDto(
    Guid SpaceGroupEntityId,
    int ParksolSpaceGroupId,
    string? Description,
    string? LogicalAddress,
    ParksolSpaceGroupType SpaceGroupType,
    bool ActiveInParksol,
    bool ForDeletion,
    MappingConfirmationStatus MappingStatus,
    DateTimeOffset LastSyncedAtUtc,
    OccupancyMetrics Occupancy,
    SpaceGroupValidationDto? Validation = null,
    bool IncludedInTotals = false);

public sealed record SpaceGroupValidationDto(
    SpaceGroupValidationStatus Status,
    IReadOnlyList<int> ConcentratorIds,
    IReadOnlyList<string> Reasons);

/// <summary>
/// Controller (ZC) health for one floor or a whole project. Built only from documented concentrator fields;
/// "offline or unknown" sensors are sensors whose controller is not Available. Their individual state is not asserted.
/// </summary>
public sealed record FloorControllerSummaryDto(
    int ConfirmedControllerCount,
    int PendingControllerCount,
    int AvailableControllerCount,
    int UnavailableControllerCount,
    int UnknownControllerCount,
    int InventorySensorCount,
    int SensorsOfflineOrUnknown,
    int InactiveSensorCount,
    int UncoveredSensorCount,
    bool IsDegraded,
    IReadOnlyList<ControllerHealthItemDto> Controllers)
{
    public static FloorControllerSummaryDto Empty { get; } = new(0, 0, 0, 0, 0, 0, 0, 0, 0, false, []);
}

public sealed record ControllerHealthItemDto(
    int ParksolConcentratorId,
    string? Description,
    string? IpAddress,
    ControllerHealth Health,
    int SensorCount,
    MappingConfirmationStatus MappingStatus);

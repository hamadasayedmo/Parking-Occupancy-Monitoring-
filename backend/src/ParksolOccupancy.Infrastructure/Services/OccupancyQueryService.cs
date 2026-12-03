using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Application.Contracts;
using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Models;
using ParksolOccupancy.Domain.Services;
using ParksolOccupancy.Infrastructure.Persistence;

namespace ParksolOccupancy.Infrastructure.Services;

public sealed class OccupancyQueryService : IOccupancyQueryService
{
    private readonly ParksolOccupancyDbContext _db;
    private readonly IParksolSynchronizationService _syncService;
    private readonly IOptionsMonitor<ParksolOptions> _parksolOptions;
    private readonly IOptionsMonitor<OccupancyOptions> _occupancyOptions;

    public OccupancyQueryService(
        ParksolOccupancyDbContext db,
        IParksolSynchronizationService syncService,
        IOptionsMonitor<ParksolOptions> parksolOptions,
        IOptionsMonitor<OccupancyOptions> occupancyOptions)
    {
        _db = db;
        _syncService = syncService;
        _parksolOptions = parksolOptions;
        _occupancyOptions = occupancyOptions;
    }

    public async Task<OverallDashboardDto> GetOverallDashboardAsync(CancellationToken cancellationToken = default)
    {
        var syncStatus = await GetSyncStatusSummaryAsync(cancellationToken);
        var reservedPolicy = _occupancyOptions.CurrentValue.ReservedSpacePolicy;
        var validationMode = _occupancyOptions.CurrentValue.SpaceGroupValidationMode;
        var concentrators = await ConcentratorContext.LoadAsync(_db, _parksolOptions.CurrentValue.SyncIntervalSeconds, cancellationToken);

        var projects = await _db.ParkingProjects
            .AsNoTracking()
            .Where(p => p.IsActive)
            .Include(p => p.Floors.Where(f => f.IsActive))
                .ThenInclude(f => f.SpaceGroupMappings)
                    .ThenInclude(m => m.ParksolSpaceGroup)
                        .ThenInclude(g => g!.LatestSnapshot)
            .Include(p => p.Floors.Where(f => f.IsActive))
                .ThenInclude(f => f.SpaceGroupMappings)
                    .ThenInclude(m => m.ParksolSpaceGroup)
                        .ThenInclude(g => g!.Sensors)
            .AsSplitQuery()
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        var totalDiscoveredGroups = await _db.ParksolSpaceGroups.CountAsync(cancellationToken);
        var mappedGroupCount = await _db.SpaceGroupFloorMappings.CountAsync(cancellationToken);
        var pendingMappingsCount = await _db.SpaceGroupFloorMappings
            .CountAsync(m => m.Status == MappingConfirmationStatus.PendingConfirmation, cancellationToken);
        var unmappedCount = Math.Max(0, totalDiscoveredGroups - mappedGroupCount);

        var projectCards = new List<ProjectOccupancyCardDto>();
        var overallConfirmedGroupMetrics = new List<OccupancyMetrics>();
        var seenSpaceGroupIdsAcrossSystem = new HashSet<(string SourceKey, int GroupId)>();
        var anyMockSnapshot = false;

        foreach (var project in projects)
        {
            var projectGroupMetrics = new List<OccupancyMetrics>();
            var confirmedGroupsInProject = 0;

            foreach (var floor in project.Floors.OrderBy(f => f.DisplayOrder).ThenBy(f => f.Name))
            {
                // Strictly aggregate ONLY Confirmed mappings — never PendingConfirmation or Excluded!
                var confirmedMappings = floor.SpaceGroupMappings
                    .Where(m => m.Status == MappingConfirmationStatus.Confirmed && m.ParksolSpaceGroup is not null)
                    .ToList();

                foreach (var mapping in confirmedMappings)
                {
                    var group = mapping.ParksolSpaceGroup!;
                    var validation = SpaceGroupFloorValidator.Validate(group, floor.Id, concentrators.Assignments);
                    if (!validation.AllowsCounting(validationMode))
                    {
                        continue;
                    }

                    if (!seenSpaceGroupIdsAcrossSystem.Add((group.ParksolSourceKey, group.ParksolSpaceGroupId)))
                    {
                        continue;
                    }

                    if ((group.LatestSnapshot?.DataSourceMode ?? group.DataSourceMode) == ParksolDataSourceMode.Mock)
                    {
                        anyMockSnapshot = true;
                    }

                    var groupMetrics = OccupancyCalculator.CalculateForSpaceGroup(
                        group,
                        group.LatestSnapshot,
                        reservedPolicy);

                    confirmedGroupsInProject++;
                    projectGroupMetrics.Add(groupMetrics);
                    overallConfirmedGroupMetrics.Add(groupMetrics);
                }
            }

            var projectRollup = OccupancyCalculator.Aggregate(projectGroupMetrics);
            projectCards.Add(new ProjectOccupancyCardDto(
                ProjectId: project.Id,
                Code: project.Code,
                Name: project.Name,
                Description: project.Description,
                Location: project.Location,
                IsActive: project.IsActive,
                FloorCount: project.Floors.Count,
                ConfirmedSpaceGroupCount: confirmedGroupsInProject,
                Occupancy: projectRollup));
        }

        var overallRollup = OccupancyCalculator.Aggregate(overallConfirmedGroupMetrics);
        var isMock = syncStatus.IsMockData || anyMockSnapshot;
        var reportedConcentrators = concentrators.Concentrators.Where(c => c.ReportedInLatestInventory).ToList();

        return new OverallDashboardDto(
            DataSourceMode: syncStatus.DataSourceMode,
            IsMockData: isMock,
            ReservedSpacePolicy: reservedPolicy,
            SyncStatus: syncStatus,
            OverallOccupancy: overallRollup,
            Projects: projectCards,
            TotalDiscoveredSpaceGroups: totalDiscoveredGroups,
            UnmappedSpaceGroupsCount: unmappedCount,
            PendingConfirmationMappingsCount: pendingMappingsCount,
            ValidationMode: validationMode,
            TotalDiscoveredConcentrators: reportedConcentrators.Count,
            UnmappedConcentratorsCount: reportedConcentrators.Count(c => c.Mapping is null),
            PendingConcentratorMappingsCount: concentrators.Concentrators.Count(c =>
                c.Mapping?.Status == MappingConfirmationStatus.PendingConfirmation));
    }

    public async Task<ProjectDetailOccupancyDto?> GetProjectDetailAsync(
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        var project = await _db.ParkingProjects
            .AsNoTracking()
            .Include(p => p.Floors)
                .ThenInclude(f => f.SpaceGroupMappings)
                    .ThenInclude(m => m.ParksolSpaceGroup)
                        .ThenInclude(g => g!.LatestSnapshot)
            .Include(p => p.Floors)
                .ThenInclude(f => f.SpaceGroupMappings)
                    .ThenInclude(m => m.ParksolSpaceGroup)
                        .ThenInclude(g => g!.Sensors)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken);

        if (project is null)
        {
            return null;
        }

        var syncStatus = await GetSyncStatusSummaryAsync(cancellationToken);
        var reservedPolicy = _occupancyOptions.CurrentValue.ReservedSpacePolicy;
        var validationMode = _occupancyOptions.CurrentValue.SpaceGroupValidationMode;
        var concentrators = await ConcentratorContext.LoadAsync(_db, _parksolOptions.CurrentValue.SyncIntervalSeconds, cancellationToken);
        var seenSpaceGroupIds = new HashSet<(string SourceKey, int GroupId)>();
        var anyMockSnapshot = false;

        var floorDtos = new List<FloorOccupancyDto>();
        var floorControllerSummaries = new List<FloorControllerSummaryDto>();
        var projectConfirmedMetrics = new List<OccupancyMetrics>();

        foreach (var floor in project.Floors.OrderBy(f => f.DisplayOrder).ThenBy(f => f.Name))
        {
            var floorConfirmedMetrics = new List<OccupancyMetrics>();
            var floorCountedGroups = new List<ParksolSpaceGroup>();
            var groupSummaries = new List<MappedSpaceGroupSummaryDto>();
            var excludedCount = 0;

            foreach (var mapping in floor.SpaceGroupMappings.OrderBy(m => m.ParksolSpaceGroup?.ParksolSpaceGroupId))
            {
                if (mapping.ParksolSpaceGroup is null)
                {
                    continue;
                }

                var group = mapping.ParksolSpaceGroup;
                var groupMetrics = OccupancyCalculator.CalculateForSpaceGroup(
                    group,
                    group.LatestSnapshot,
                    reservedPolicy);

                if ((group.LatestSnapshot?.DataSourceMode ?? group.DataSourceMode) == ParksolDataSourceMode.Mock)
                {
                    anyMockSnapshot = true;
                }

                var validation = SpaceGroupFloorValidator.Validate(group, floor.Id, concentrators.Assignments);
                var included = floor.IsActive &&
                               mapping.Status == MappingConfirmationStatus.Confirmed &&
                               validation.AllowsCounting(validationMode) &&
                               seenSpaceGroupIds.Add((group.ParksolSourceKey, group.ParksolSpaceGroupId));

                if (included)
                {
                    floorConfirmedMetrics.Add(groupMetrics);
                    floorCountedGroups.Add(group);
                    projectConfirmedMetrics.Add(groupMetrics);
                }
                else if (mapping.Status == MappingConfirmationStatus.Confirmed && floor.IsActive)
                {
                    excludedCount++;
                }

                groupSummaries.Add(new MappedSpaceGroupSummaryDto(
                    SpaceGroupEntityId: group.Id,
                    ParksolSpaceGroupId: group.ParksolSpaceGroupId,
                    Description: group.Description,
                    LogicalAddress: group.LogicalAddress,
                    SpaceGroupType: group.SpaceGroupType,
                    ActiveInParksol: group.Active,
                    ForDeletion: group.ForDeletion ?? false,
                    MappingStatus: mapping.Status,
                    LastSyncedAtUtc: group.LastSyncedAtUtc,
                    Occupancy: groupMetrics,
                    Validation: ConcentratorContext.ToDto(validation),
                    IncludedInTotals: included));
            }

            var controllerSummary = concentrators.SummarizeFloor(floor.Id, floorCountedGroups);
            if (floor.IsActive)
            {
                floorControllerSummaries.Add(controllerSummary);
            }

            var floorRollup = OccupancyCalculator.Aggregate(floorConfirmedMetrics);
            floorDtos.Add(new FloorOccupancyDto(
                FloorId: floor.Id,
                Code: floor.Code,
                Name: floor.Name,
                Description: floor.Description,
                DisplayOrder: floor.DisplayOrder,
                IsActive: floor.IsActive,
                ConfirmedSpaceGroupCount: floorConfirmedMetrics.Count,
                Occupancy: floorRollup,
                SpaceGroups: groupSummaries,
                ExcludedSpaceGroupCount: excludedCount,
                Controllers: controllerSummary));
        }

        var projectRollup = OccupancyCalculator.Aggregate(projectConfirmedMetrics);

        return new ProjectDetailOccupancyDto(
            ProjectId: project.Id,
            Code: project.Code,
            Name: project.Name,
            Description: project.Description,
            Location: project.Location,
            IsActive: project.IsActive,
            DataSourceMode: syncStatus.DataSourceMode,
            IsMockData: syncStatus.IsMockData || anyMockSnapshot,
            ReservedSpacePolicy: reservedPolicy,
            SyncStatus: syncStatus,
            Occupancy: projectRollup,
            Floors: floorDtos,
            ValidationMode: validationMode,
            Controllers: ConcentratorContext.Combine(floorControllerSummaries));
    }

    public async Task<SyncStatusSummaryDto> GetSyncStatusSummaryAsync(CancellationToken cancellationToken = default)
    {
        var opts = _parksolOptions.CurrentValue;

        var latestAttempt = await _db.SyncExecutionLogs
            .AsNoTracking()
            .OrderByDescending(x => x.StartedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var latestSuccess = await _db.SyncExecutionLogs
            .AsNoTracking()
            .Where(x => x.Succeeded)
            .OrderByDescending(x => x.CompletedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        var isMock = opts.Mode == ParksolDataSourceMode.Mock;
        var isConnected = latestAttempt?.Succeeded == true;

        var connectionStatus = latestAttempt switch
        {
            null => isMock ? "Mock Ready (Awaiting Initial Sync)" : "Awaiting Initial Sync",
            { Succeeded: true } => isMock ? "Mock Mode Active (Simulated Parksol v6.8.3)" : "Connected to Parksol API",
            { ErrorCategory: "LicenseDisabled" } => "Parksol REST API disabled by license",
            { ErrorCategory: "Tls" } => "Parksol HTTPS certificate not trusted",
            { ErrorCategory: "Network" } => "Parksol server unreachable",
            { ErrorCategory: "Unauthorized" or "Forbidden" } => "Parksol credentials rejected",
            _ => "Degraded / Sync Error"
        };

        return new SyncStatusSummaryDto(
            DataSourceMode: opts.Mode,
            IsMockData: isMock,
            IsConnected: isConnected,
            ConnectionStatus: connectionStatus,
            SyncIntervalSeconds: opts.SyncIntervalSeconds,
            IsSyncRunning: _syncService.IsRunning,
            LastSyncAttemptAtUtc: latestAttempt?.CompletedAtUtc ?? latestAttempt?.StartedAtUtc,
            LastSuccessfulSyncAtUtc: latestSuccess?.CompletedAtUtc,
            LastSyncError: latestAttempt?.Succeeded == false ? latestAttempt.ErrorMessage : null,
            LastSyncErrorCategory: latestAttempt?.Succeeded == false ? latestAttempt.ErrorCategory : null);
    }
}

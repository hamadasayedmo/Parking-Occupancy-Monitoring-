using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Application.Contracts;
using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Services;
using ParksolOccupancy.Infrastructure.Persistence;

namespace ParksolOccupancy.Infrastructure.Services;

public sealed class MappingManagementService : IMappingManagementService
{
    private const string DefaultSourceKey = "default";
    private readonly ParksolOccupancyDbContext _db;
    private readonly IOptionsMonitor<OccupancyOptions> _occupancyOptions;
    private readonly IOptionsMonitor<ParksolOptions> _parksolOptions;
    private readonly ILogger<MappingManagementService> _logger;

    public MappingManagementService(
        ParksolOccupancyDbContext db,
        IOptionsMonitor<OccupancyOptions> occupancyOptions,
        IOptionsMonitor<ParksolOptions> parksolOptions,
        ILogger<MappingManagementService> logger)
    {
        _db = db;
        _occupancyOptions = occupancyOptions;
        _parksolOptions = parksolOptions;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ProjectWithFloorsDto>> GetProjectsAsync(CancellationToken cancellationToken = default)
    {
        var projects = await _db.ParkingProjects
            .AsNoTracking()
            .Include(p => p.Floors)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        return projects.Select(MapProject).ToList();
    }

    public async Task<ProjectWithFloorsDto> CreateProjectAsync(
        SaveProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var duplicate = await _db.ParkingProjects
            .AnyAsync(p => p.Code == normalizedCode, cancellationToken);

        if (duplicate)
        {
            throw new DomainConflictException($"A parking project with code '{normalizedCode}' already exists.");
        }

        var now = DateTimeOffset.UtcNow;
        var project = new ParkingProject
        {
            Code = normalizedCode,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim(),
            IsActive = request.IsActive,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.ParkingProjects.Add(project);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created internal ParkingProject {ProjectCode} ({ProjectId}).", project.Code, project.Id);
        return MapProject(project);
    }

    public async Task<ProjectWithFloorsDto> UpdateProjectAsync(
        Guid projectId,
        SaveProjectRequest request,
        CancellationToken cancellationToken = default)
    {
        var project = await _db.ParkingProjects
            .Include(p => p.Floors)
            .FirstOrDefaultAsync(p => p.Id == projectId, cancellationToken)
            ?? throw new DomainNotFoundException($"Parking project '{projectId}' was not found.");

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var duplicate = await _db.ParkingProjects
            .AnyAsync(p => p.Id != projectId && p.Code == normalizedCode, cancellationToken);

        if (duplicate)
        {
            throw new DomainConflictException($"Another parking project already uses code '{normalizedCode}'.");
        }

        project.Code = normalizedCode;
        project.Name = request.Name.Trim();
        project.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        project.Location = string.IsNullOrWhiteSpace(request.Location) ? null : request.Location.Trim();
        project.IsActive = request.IsActive;
        project.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return MapProject(project);
    }

    public async Task<FloorItemDto> CreateFloorAsync(
        Guid projectId,
        SaveFloorRequest request,
        CancellationToken cancellationToken = default)
    {
        var projectExists = await _db.ParkingProjects.AnyAsync(p => p.Id == projectId, cancellationToken);
        if (!projectExists)
        {
            throw new DomainNotFoundException($"Parking project '{projectId}' was not found.");
        }

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var duplicate = await _db.ParkingFloors
            .AnyAsync(f => f.ParkingProjectId == projectId && f.Code == normalizedCode, cancellationToken);

        if (duplicate)
        {
            throw new DomainConflictException(
                $"A floor/area with code '{normalizedCode}' already exists in project '{projectId}'.");
        }

        var now = DateTimeOffset.UtcNow;
        var floor = new ParkingFloor
        {
            ParkingProjectId = projectId,
            Code = normalizedCode,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            DisplayOrder = request.DisplayOrder,
            IsActive = request.IsActive,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        _db.ParkingFloors.Add(floor);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Created ParkingFloor {FloorCode} ({FloorId}) under Project {ProjectId}.",
            floor.Code,
            floor.Id,
            projectId);

        return MapFloor(floor);
    }

    public async Task<FloorItemDto> UpdateFloorAsync(
        Guid projectId,
        Guid floorId,
        SaveFloorRequest request,
        CancellationToken cancellationToken = default)
    {
        var floor = await _db.ParkingFloors
            .FirstOrDefaultAsync(f => f.Id == floorId && f.ParkingProjectId == projectId, cancellationToken)
            ?? throw new DomainNotFoundException($"Parking floor '{floorId}' was not found in project '{projectId}'.");

        var normalizedCode = request.Code.Trim().ToUpperInvariant();
        var duplicate = await _db.ParkingFloors
            .AnyAsync(
                f => f.ParkingProjectId == projectId && f.Id != floorId && f.Code == normalizedCode,
                cancellationToken);

        if (duplicate)
        {
            throw new DomainConflictException(
                $"Another floor/area in this project already uses code '{normalizedCode}'.");
        }

        floor.Code = normalizedCode;
        floor.Name = request.Name.Trim();
        floor.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        floor.DisplayOrder = request.DisplayOrder;
        floor.IsActive = request.IsActive;
        floor.UpdatedAtUtc = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return MapFloor(floor);
    }

    public async Task<IReadOnlyList<DiscoveredSpaceGroupAdminDto>> GetDiscoveredSpaceGroupsAsync(
        CancellationToken cancellationToken = default)
    {
        var allGroups = await _db.ParksolSpaceGroups
            .AsNoTracking()
            .Include(g => g.LatestSnapshot)
            .Include(g => g.Sensors)
            .Include(g => g.Mapping)
                .ThenInclude(m => m!.ParkingFloor)
                    .ThenInclude(f => f!.ParkingProject)
            .Where(g => g.ParksolSourceKey == DefaultSourceKey)
            .OrderBy(g => g.ParksolSpaceGroupId)
            .ToListAsync(cancellationToken);

        var allOverlaps = SpaceGroupOverlapDetector.FindSensorOverlaps(allGroups);
        var reservedPolicy = _occupancyOptions.CurrentValue.ReservedSpacePolicy;
        var concentrators = await ConcentratorContext.LoadAsync(_db, _parksolOptions.CurrentValue.SyncIntervalSeconds, cancellationToken);

        return allGroups
            .Select(g => MapDiscoveredSpaceGroup(g, allOverlaps, reservedPolicy, concentrators))
            .ToList();
    }

    public async Task<SpaceGroupRawTelemetryDto?> GetSpaceGroupRawTelemetryAsync(
        int parksolSpaceGroupId,
        CancellationToken cancellationToken = default)
    {
        var group = await _db.ParksolSpaceGroups
            .AsNoTracking()
            .Include(g => g.LatestSnapshot)
            .FirstOrDefaultAsync(
                g => g.ParksolSourceKey == DefaultSourceKey && g.ParksolSpaceGroupId == parksolSpaceGroupId,
                cancellationToken);

        if (group is null)
        {
            return null;
        }

        return new SpaceGroupRawTelemetryDto(
            ParksolSpaceGroupId: group.ParksolSpaceGroupId,
            DataSourceMode: group.LatestSnapshot?.DataSourceMode ?? group.DataSourceMode,
            CapturedAtUtc: group.LatestSnapshot?.CapturedAtUtc,
            RawSpaceGroupJson: group.LatestSnapshot?.RawSpaceGroupJson,
            RawSpaceGroupStatusJson: group.LatestSnapshot?.RawSpaceGroupStatusJson,
            RawSensorDetectorsStatusJson: group.LatestSnapshot?.RawSensorDetectorsStatusJson);
    }

    public async Task<DiscoveredSpaceGroupAdminDto> AssignSpaceGroupMappingAsync(
        int parksolSpaceGroupId,
        AssignSpaceGroupMappingRequest request,
        CancellationToken cancellationToken = default)
    {
        var group = await _db.ParksolSpaceGroups
            .Include(g => g.LatestSnapshot)
            .Include(g => g.Sensors)
            .Include(g => g.Mapping)
            .FirstOrDefaultAsync(
                g => g.ParksolSourceKey == DefaultSourceKey && g.ParksolSpaceGroupId == parksolSpaceGroupId,
                cancellationToken)
            ?? throw new DomainNotFoundException(
                $"Parksol SpaceGroup '{parksolSpaceGroupId}' has not been discovered yet. Run synchronization first.");

        var floor = await _db.ParkingFloors
            .Include(f => f.ParkingProject)
            .FirstOrDefaultAsync(f => f.Id == request.ParkingFloorId, cancellationToken)
            ?? throw new DomainNotFoundException($"Target ParkingFloor '{request.ParkingFloorId}' was not found.");

        if (request.Status == MappingConfirmationStatus.Confirmed)
        {
            await EnsureNoConfirmedSensorOverlapAsync(group, cancellationToken);
        }

        var now = DateTimeOffset.UtcNow;
        var actor = string.IsNullOrWhiteSpace(request.ActorName) ? "administrator" : request.ActorName.Trim();

        if (group.Mapping is null)
        {
            group.Mapping = new SpaceGroupFloorMapping
            {
                ParksolSpaceGroupEntityId = group.Id,
                ParkingFloorId = floor.Id,
                Status = request.Status,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                ConfiguredBy = actor,
                ConfiguredAtUtc = now,
                ConfirmedBy = request.Status == MappingConfirmationStatus.Confirmed ? actor : null,
                ConfirmedAtUtc = request.Status == MappingConfirmationStatus.Confirmed ? now : null
            };
            _db.SpaceGroupFloorMappings.Add(group.Mapping);
        }
        else
        {
            group.Mapping.ParkingFloorId = floor.Id;
            group.Mapping.Status = request.Status;
            group.Mapping.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            group.Mapping.ConfiguredBy = actor;
            group.Mapping.ConfiguredAtUtc = now;

            if (request.Status == MappingConfirmationStatus.Confirmed)
            {
                group.Mapping.ConfirmedBy = actor;
                group.Mapping.ConfirmedAtUtc = now;
            }
            else
            {
                group.Mapping.ConfirmedBy = null;
                group.Mapping.ConfirmedAtUtc = null;
            }
        }

        group.Mapping.ParkingFloor = floor;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Assigned Parksol SpaceGroup {SpaceGroupId} to Floor {FloorCode} (Project {ProjectCode}) with Status={MappingStatus} by {Actor}.",
            parksolSpaceGroupId,
            floor.Code,
            floor.ParkingProject?.Code,
            request.Status,
            actor);

        return await LoadSingleDiscoveredSpaceGroupDtoAsync(parksolSpaceGroupId, cancellationToken);
    }

    public async Task<DiscoveredSpaceGroupAdminDto> UpdateMappingStatusAsync(
        int parksolSpaceGroupId,
        UpdateMappingStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var group = await _db.ParksolSpaceGroups
            .Include(g => g.Sensors)
            .Include(g => g.Mapping)
            .FirstOrDefaultAsync(
                g => g.ParksolSourceKey == DefaultSourceKey && g.ParksolSpaceGroupId == parksolSpaceGroupId,
                cancellationToken)
            ?? throw new DomainNotFoundException($"Parksol SpaceGroup '{parksolSpaceGroupId}' was not found.");

        if (group.Mapping is null)
        {
            throw new DomainNotFoundException(
                $"Parksol SpaceGroup '{parksolSpaceGroupId}' does not have a floor mapping yet. Assign it to a floor first.");
        }

        if (request.Status == MappingConfirmationStatus.Confirmed)
        {
            await EnsureNoConfirmedSensorOverlapAsync(group, cancellationToken);
        }

        var now = DateTimeOffset.UtcNow;
        var actor = string.IsNullOrWhiteSpace(request.ActorName) ? "administrator" : request.ActorName.Trim();

        group.Mapping.Status = request.Status;
        if (request.Notes is not null)
        {
            group.Mapping.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        }

        if (request.Status == MappingConfirmationStatus.Confirmed)
        {
            group.Mapping.ConfirmedBy = actor;
            group.Mapping.ConfirmedAtUtc = now;
        }
        else
        {
            group.Mapping.ConfirmedBy = null;
            group.Mapping.ConfirmedAtUtc = null;
        }

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated mapping status for Parksol SpaceGroup {SpaceGroupId} to {MappingStatus} by {Actor}.",
            parksolSpaceGroupId,
            request.Status,
            actor);

        return await LoadSingleDiscoveredSpaceGroupDtoAsync(parksolSpaceGroupId, cancellationToken);
    }

    public async Task RemoveMappingAsync(
        int parksolSpaceGroupId,
        CancellationToken cancellationToken = default)
    {
        var mapping = await _db.SpaceGroupFloorMappings
            .Include(m => m.ParksolSpaceGroup)
            .FirstOrDefaultAsync(
                m => m.ParksolSpaceGroup!.ParksolSourceKey == DefaultSourceKey &&
                     m.ParksolSpaceGroup.ParksolSpaceGroupId == parksolSpaceGroupId,
                cancellationToken)
            ?? throw new DomainNotFoundException(
                $"No mapping exists for Parksol SpaceGroup '{parksolSpaceGroupId}'.");

        _db.SpaceGroupFloorMappings.Remove(mapping);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Removed floor mapping for Parksol SpaceGroup {SpaceGroupId}.", parksolSpaceGroupId);
    }

    public async Task<IReadOnlyList<ConcentratorAdminDto>> GetConcentratorsAsync(
        CancellationToken cancellationToken = default)
    {
        var context = await ConcentratorContext.LoadAsync(
            _db,
            _parksolOptions.CurrentValue.SyncIntervalSeconds,
            cancellationToken);

        var spaceGroupByConcentrator = await _db.ParksolSpaceGroupSensors
            .AsNoTracking()
            .Where(s => s.ConcentratorId != null && s.ParksolSpaceGroup!.ParksolSourceKey == DefaultSourceKey)
            .Select(s => new { ConcentratorId = s.ConcentratorId!.Value, s.ParksolSpaceGroup!.ParksolSpaceGroupId })
            .Distinct()
            .ToListAsync(cancellationToken);

        var groupsByConcentrator = spaceGroupByConcentrator
            .GroupBy(x => x.ConcentratorId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<int>)g.Select(x => x.ParksolSpaceGroupId).Distinct().OrderBy(id => id).ToList());

        return context.Concentrators.Select(c => MapConcentrator(c, context, groupsByConcentrator)).ToList();
    }

    public async Task<ConcentratorAdminDto> AssignConcentratorMappingAsync(
        int parksolConcentratorId,
        AssignSpaceGroupMappingRequest request,
        CancellationToken cancellationToken = default)
    {
        var concentrator = await _db.ParksolConcentrators
            .Include(c => c.Sensors)
            .Include(c => c.Mapping)
            .FirstOrDefaultAsync(
                c => c.ParksolSourceKey == DefaultSourceKey && c.ParksolConcentratorId == parksolConcentratorId,
                cancellationToken)
            ?? throw new DomainNotFoundException($"Parksol concentrator '{parksolConcentratorId}' was not found.");

        var floor = await _db.ParkingFloors
            .Include(f => f.ParkingProject)
            .FirstOrDefaultAsync(f => f.Id == request.ParkingFloorId, cancellationToken)
            ?? throw new DomainNotFoundException($"Target ParkingFloor '{request.ParkingFloorId}' was not found.");

        var now = DateTimeOffset.UtcNow;
        var actor = string.IsNullOrWhiteSpace(request.ActorName) ? "administrator" : request.ActorName.Trim();

        if (concentrator.Mapping is null)
        {
            concentrator.Mapping = new ConcentratorFloorMapping
            {
                ConcentratorEntityId = concentrator.Id,
                ParkingFloorId = floor.Id,
                Status = request.Status,
                Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim(),
                ConfiguredBy = actor,
                ConfiguredAtUtc = now,
                ConfirmedBy = request.Status == MappingConfirmationStatus.Confirmed ? actor : null,
                ConfirmedAtUtc = request.Status == MappingConfirmationStatus.Confirmed ? now : null
            };
            _db.ConcentratorFloorMappings.Add(concentrator.Mapping);
        }
        else
        {
            concentrator.Mapping.ParkingFloorId = floor.Id;
            concentrator.Mapping.Status = request.Status;
            concentrator.Mapping.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
            concentrator.Mapping.ConfiguredBy = actor;
            concentrator.Mapping.ConfiguredAtUtc = now;

            if (request.Status == MappingConfirmationStatus.Confirmed)
            {
                concentrator.Mapping.ConfirmedBy = actor;
                concentrator.Mapping.ConfirmedAtUtc = now;
            }
            else
            {
                concentrator.Mapping.ConfirmedBy = null;
                concentrator.Mapping.ConfirmedAtUtc = null;
            }
        }

        concentrator.Mapping.ParkingFloor = floor;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Assigned Parksol concentrator {ConcentratorId} to Floor {FloorCode} (Project {ProjectCode}) with Status={MappingStatus} by {Actor}.",
            parksolConcentratorId,
            floor.Code,
            floor.ParkingProject?.Code,
            request.Status,
            actor);

        return (await GetConcentratorsAsync(cancellationToken)).First(c => c.ParksolConcentratorId == parksolConcentratorId);
    }

    public async Task<ConcentratorAdminDto> UpdateConcentratorMappingStatusAsync(
        int parksolConcentratorId,
        UpdateMappingStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        var concentrator = await _db.ParksolConcentrators
            .Include(c => c.Mapping)
            .FirstOrDefaultAsync(
                c => c.ParksolSourceKey == DefaultSourceKey && c.ParksolConcentratorId == parksolConcentratorId,
                cancellationToken)
            ?? throw new DomainNotFoundException($"Parksol concentrator '{parksolConcentratorId}' was not found.");

        if (concentrator.Mapping is null)
        {
            throw new DomainNotFoundException(
                $"Parksol concentrator '{parksolConcentratorId}' does not have a floor mapping yet. Assign it to a floor first.");
        }

        var now = DateTimeOffset.UtcNow;
        var actor = string.IsNullOrWhiteSpace(request.ActorName) ? "administrator" : request.ActorName.Trim();

        concentrator.Mapping.Status = request.Status;
        if (request.Notes is not null)
        {
            concentrator.Mapping.Notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        }

        if (request.Status == MappingConfirmationStatus.Confirmed)
        {
            concentrator.Mapping.ConfirmedBy = actor;
            concentrator.Mapping.ConfirmedAtUtc = now;
        }
        else
        {
            concentrator.Mapping.ConfirmedBy = null;
            concentrator.Mapping.ConfirmedAtUtc = null;
        }

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Updated mapping status for Parksol concentrator {ConcentratorId} to {MappingStatus} by {Actor}.",
            parksolConcentratorId,
            request.Status,
            actor);

        return (await GetConcentratorsAsync(cancellationToken)).First(c => c.ParksolConcentratorId == parksolConcentratorId);
    }

    public async Task RemoveConcentratorMappingAsync(
        int parksolConcentratorId,
        CancellationToken cancellationToken = default)
    {
        var mapping = await _db.ConcentratorFloorMappings
            .Include(m => m.Concentrator)
            .FirstOrDefaultAsync(
                m => m.Concentrator!.ParksolSourceKey == DefaultSourceKey &&
                     m.Concentrator.ParksolConcentratorId == parksolConcentratorId,
                cancellationToken)
            ?? throw new DomainNotFoundException(
                $"No mapping exists for Parksol concentrator '{parksolConcentratorId}'.");

        _db.ConcentratorFloorMappings.Remove(mapping);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Removed floor mapping for Parksol concentrator {ConcentratorId}.", parksolConcentratorId);
    }

    private static ConcentratorAdminDto MapConcentrator(
        ParksolConcentrator concentrator,
        ConcentratorContext context,
        IReadOnlyDictionary<int, IReadOnlyList<int>> groupsByConcentrator)
    {
        SpaceGroupMappingAdminInfoDto? mappingDto = null;
        if (concentrator.Mapping?.ParkingFloor?.ParkingProject is not null)
        {
            var m = concentrator.Mapping;
            var f = m.ParkingFloor!;
            var p = f.ParkingProject!;
            mappingDto = new SpaceGroupMappingAdminInfoDto(
                MappingId: m.Id,
                ParkingProjectId: p.Id,
                ProjectCode: p.Code,
                ProjectName: p.Name,
                ParkingFloorId: f.Id,
                FloorCode: f.Code,
                FloorName: f.Name,
                Status: m.Status,
                Notes: m.Notes,
                ConfiguredBy: m.ConfiguredBy,
                ConfiguredAtUtc: m.ConfiguredAtUtc,
                ConfirmedBy: m.ConfirmedBy,
                ConfirmedAtUtc: m.ConfirmedAtUtc);
        }

        groupsByConcentrator.TryGetValue(concentrator.ParksolConcentratorId, out var spaceGroupIds);

        return new ConcentratorAdminDto(
            ConcentratorEntityId: concentrator.Id,
            ParksolConcentratorId: concentrator.ParksolConcentratorId,
            Description: concentrator.Description,
            LogicalAddress: concentrator.LogicalAddress,
            IpAddress: concentrator.IpAddress,
            Port: concentrator.Port,
            ConcentratorType: concentrator.ConcentratorType,
            Active: concentrator.Active,
            ReportedInLatestInventory: concentrator.ReportedInLatestInventory,
            Health: context.HealthOf(concentrator),
            StatusActive: concentrator.StatusActive,
            StatusServiceMode: concentrator.StatusServiceMode,
            StatusReadErrorCount: concentrator.StatusReadErrorCount,
            StatusChangeTimestampUtc: concentrator.StatusChangeTimestampUtc,
            StatusReadAtUtc: concentrator.StatusReadAtUtc,
            StatusError: concentrator.StatusError,
            InventoryReadAtUtc: concentrator.InventoryReadAtUtc,
            SensorCount: concentrator.Sensors.Count,
            InactiveSensorCount: concentrator.Sensors.Count(s => !s.SensorActive),
            DataSourceMode: concentrator.DataSourceMode,
            Mapping: mappingDto,
            SpaceGroupIds: spaceGroupIds ?? []);
    }

    private async Task EnsureNoConfirmedSensorOverlapAsync(
        ParksolSpaceGroup candidateGroup,
        CancellationToken cancellationToken)
    {
        if (candidateGroup.ForDeletion == true)
        {
            throw new DomainConflictException(
                $"Cannot confirm Parksol SpaceGroup {candidateGroup.ParksolSpaceGroupId} because Parksol marks it forDeletion=true.");
        }

        if (candidateGroup.Sensors.Count == 0)
        {
            return;
        }

        var otherConfirmedGroups = await _db.ParksolSpaceGroups
            .AsNoTracking()
            .Include(g => g.Sensors)
            .Include(g => g.Mapping)
            .Where(g =>
                g.ParksolSourceKey == candidateGroup.ParksolSourceKey &&
                g.Id != candidateGroup.Id &&
                g.Mapping != null &&
                g.Mapping.Status == MappingConfirmationStatus.Confirmed)
            .ToListAsync(cancellationToken);

        var checkList = new List<ParksolSpaceGroup>(otherConfirmedGroups) { candidateGroup };
        var conflicts = SpaceGroupOverlapDetector.FindSensorOverlaps(checkList)
            .Where(c =>
                c.FirstParksolSpaceGroupId == candidateGroup.ParksolSpaceGroupId ||
                c.SecondParksolSpaceGroupId == candidateGroup.ParksolSpaceGroupId)
            .ToList();

        if (conflicts.Count > 0)
        {
            var firstConflict = conflicts[0];
            var otherGroupId = firstConflict.FirstParksolSpaceGroupId == candidateGroup.ParksolSpaceGroupId
                ? firstConflict.SecondParksolSpaceGroupId
                : firstConflict.FirstParksolSpaceGroupId;
            var sampleSensors = string.Join(", ", firstConflict.OverlappingSensors.Take(10));

            throw new DomainConflictException(
                $"Cannot confirm Parksol SpaceGroup {candidateGroup.ParksolSpaceGroupId} because it shares " +
                $"{firstConflict.OverlappingSensors.Count} physical sensor detector(s) (concentrator:sensor {sampleSensors}) " +
                $"with already-confirmed SpaceGroup {otherGroupId}. Confirming both would double-count parking spaces.");
        }
    }

    private async Task<DiscoveredSpaceGroupAdminDto> LoadSingleDiscoveredSpaceGroupDtoAsync(
        int parksolSpaceGroupId,
        CancellationToken cancellationToken)
    {
        var all = await GetDiscoveredSpaceGroupsAsync(cancellationToken);
        return all.First(x => x.ParksolSpaceGroupId == parksolSpaceGroupId);
    }

    private static DiscoveredSpaceGroupAdminDto MapDiscoveredSpaceGroup(
        ParksolSpaceGroup group,
        IReadOnlyList<SensorOverlapConflict> allOverlaps,
        ReservedSpacePolicy reservedPolicy,
        ConcentratorContext concentrators)
    {
        var validation = SpaceGroupFloorValidator.Validate(group, group.Mapping?.ParkingFloorId, concentrators.Assignments);
        var preview = OccupancyCalculator.CalculateForSpaceGroup(group, group.LatestSnapshot, reservedPolicy);
        var groupOverlaps = allOverlaps
            .Where(c =>
                c.FirstParksolSpaceGroupId == group.ParksolSpaceGroupId ||
                c.SecondParksolSpaceGroupId == group.ParksolSpaceGroupId)
            .ToList();

        SpaceGroupMappingAdminInfoDto? mappingDto = null;
        if (group.Mapping?.ParkingFloor?.ParkingProject is not null)
        {
            var m = group.Mapping;
            var f = m.ParkingFloor!;
            var p = f.ParkingProject!;
            mappingDto = new SpaceGroupMappingAdminInfoDto(
                MappingId: m.Id,
                ParkingProjectId: p.Id,
                ProjectCode: p.Code,
                ProjectName: p.Name,
                ParkingFloorId: f.Id,
                FloorCode: f.Code,
                FloorName: f.Name,
                Status: m.Status,
                Notes: m.Notes,
                ConfiguredBy: m.ConfiguredBy,
                ConfiguredAtUtc: m.ConfiguredAtUtc,
                ConfirmedBy: m.ConfirmedBy,
                ConfirmedAtUtc: m.ConfirmedAtUtc);
        }

        return new DiscoveredSpaceGroupAdminDto(
            SpaceGroupEntityId: group.Id,
            ParksolSourceKey: group.ParksolSourceKey,
            ParksolSpaceGroupId: group.ParksolSpaceGroupId,
            Description: group.Description,
            LogicalAddress: group.LogicalAddress,
            SpaceGroupType: group.SpaceGroupType,
            Active: group.Active,
            Configured: group.Configured,
            ForDeletion: group.ForDeletion,
            ReportedTotalSpaces: group.ReportedTotalSpaces,
            DiscoveredSensorCount: group.Sensors.Count,
            DataSourceMode: group.LatestSnapshot?.DataSourceMode ?? group.DataSourceMode,
            LastSyncedAtUtc: group.LastSyncedAtUtc,
            Mapping: mappingDto,
            PreviewOccupancy: preview,
            SensorOverlaps: groupOverlaps,
            Validation: ConcentratorContext.ToDto(validation));
    }

    private static ProjectWithFloorsDto MapProject(ParkingProject project) =>
        new(
            project.Id,
            project.Code,
            project.Name,
            project.Description,
            project.Location,
            project.IsActive,
            project.Floors
                .OrderBy(f => f.DisplayOrder)
                .ThenBy(f => f.Name)
                .Select(MapFloor)
                .ToList());

    private static FloorItemDto MapFloor(ParkingFloor floor) =>
        new(
            floor.Id,
            floor.ParkingProjectId,
            floor.Code,
            floor.Name,
            floor.Description,
            floor.DisplayOrder,
            floor.IsActive);
}

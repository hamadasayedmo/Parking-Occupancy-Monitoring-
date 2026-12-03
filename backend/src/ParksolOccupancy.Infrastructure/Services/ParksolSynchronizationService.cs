using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Application.Contracts;
using ParksolOccupancy.Application.Parksol.Models;
using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Services;
using ParksolOccupancy.Infrastructure.Persistence;

namespace ParksolOccupancy.Infrastructure.Services;

/// <summary>
/// Coordinates Parksol occupancy synchronization with a process-wide non-blocking lock
/// so scheduled polling and manual refresh triggers can never overlap.
/// </summary>
public sealed class ParksolSynchronizationService : IParksolSynchronizationService
{
    private const string DefaultSourceKey = "default";
    private readonly SemaphoreSlim _executionLock = new(1, 1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ParksolSynchronizationService> _logger;
    private readonly IOptionsMonitor<ParksolOptions> _parksolOptions;
    private volatile bool _isRunning;
    private DateTimeOffset? _lastConcentratorInventoryAtUtc;

    public ParksolSynchronizationService(
        IServiceScopeFactory scopeFactory,
        ILogger<ParksolSynchronizationService> logger,
        IOptionsMonitor<ParksolOptions> parksolOptions)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _parksolOptions = parksolOptions;
    }

    public bool IsRunning => _isRunning;

    public async Task<SyncTriggerResultDto> SynchronizeAsync(
        string triggerSource,
        CancellationToken cancellationToken = default)
    {
        if (!await _executionLock.WaitAsync(0, cancellationToken))
        {
            _logger.LogInformation(
                "Skipping synchronization trigger '{TriggerSource}' because another synchronization is already in progress.",
                triggerSource);

            return new SyncTriggerResultDto(
                SyncLogId: null,
                Executed: false,
                WasAlreadyRunning: true,
                Succeeded: false,
                DataSourceMode: ParksolDataSourceMode.Mock,
                SpaceGroupsProcessed: 0,
                StartedAtUtc: null,
                CompletedAtUtc: null,
                ErrorMessage: "A synchronization run is already in progress.");
        }

        _isRunning = true;
        var startedAt = DateTimeOffset.UtcNow;

        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ParksolOccupancyDbContext>();
            var client = scope.ServiceProvider.GetRequiredService<IParksolApiClient>();

            var syncLog = new SyncExecutionLog
            {
                StartedAtUtc = startedAt,
                TriggerSource = string.IsNullOrWhiteSpace(triggerSource) ? "Scheduled" : triggerSource,
                DataSourceMode = client.Mode
            };

            db.SyncExecutionLogs.Add(syncLog);
            await db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Starting Parksol synchronization (Trigger={TriggerSource}, Mode={DataSourceMode}).",
                syncLog.TriggerSource,
                client.Mode);

            try
            {
                var opts = _parksolOptions.CurrentValue;
                var groupsPayload = await client.GetSpaceGroupsAsync(limit: opts.ListLimit, cancellationToken: cancellationToken);
                var warnings = new List<string>();
                WarnIfListMayBeTruncated(groupsPayload.Data.Count, opts.ListLimit, "spacegroups", warnings);
                var existingGroups = await db.ParksolSpaceGroups
                    .Include(g => g.LatestSnapshot)
                    .Include(g => g.Sensors)
                    .Where(g => g.ParksolSourceKey == DefaultSourceKey)
                    .ToDictionaryAsync(g => g.ParksolSpaceGroupId, cancellationToken);

                var processedCount = 0;
                var groupErrors = new List<string>();
                ParksolErrorCategory? firstErrorCategory = null;

                foreach (var groupDto in groupsPayload.Data)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var now = DateTimeOffset.UtcNow;
                    var domainType = groupDto.ToDomainSpaceGroupType();
                    var rawGroupJson = JsonSerializer.Serialize(groupDto);

                    if (!existingGroups.TryGetValue(groupDto.Id, out var entity))
                    {
                        entity = new ParksolSpaceGroup
                        {
                            ParksolSourceKey = DefaultSourceKey,
                            ParksolSpaceGroupId = groupDto.Id,
                            FirstDiscoveredAtUtc = now
                        };
                        db.ParksolSpaceGroups.Add(entity);
                        existingGroups[groupDto.Id] = entity;
                    }

                    entity.Description = groupDto.Description;
                    entity.LogicalAddress = groupDto.LogicalAddress;
                    entity.SpaceGroupType = domainType;
                    entity.Active = groupDto.Active;
                    entity.ReportedTotalSpaces = groupDto.TotalSpaces;
                    entity.DataSourceMode = groupsPayload.DataSourceMode;
                    entity.LastSyncedAtUtc = now;

                    try
                    {
                        var statusPayload = await client.GetSpaceGroupStatusAsync(groupDto.Id, cancellationToken);

                        ParksolRawPayload<ParksolSpaceGroupSensorDetectorsStatusDto>? sensorStatusPayload = null;
                        ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>? sensorsListPayload = null;

                        if (domainType == ParksolSpaceGroupType.Sensors)
                        {
                            sensorStatusPayload = await client.GetSpaceGroupSensorDetectorsStatusAsync(
                                groupDto.Id,
                                cancellationToken);
                            sensorsListPayload = await client.GetSpaceGroupSensorDetectorsAsync(
                                groupDto.Id,
                                limit: opts.ListLimit,
                                cancellationToken: cancellationToken);
                            WarnIfListMayBeTruncated(sensorsListPayload.Data.Count, opts.ListLimit, $"spacegroups/{groupDto.Id}/sensordetectors", warnings);
                        }

                        entity.Configured = statusPayload.Data.Configured;
                        entity.OnlySystemRead = statusPayload.Data.OnlySystemRead;
                        entity.ForDeletion = statusPayload.Data.ForDeletion;

                        UpsertSnapshot(
                            db,
                            entity,
                            now,
                            groupsPayload.DataSourceMode,
                            rawGroupJson,
                            statusPayload,
                            sensorStatusPayload);

                        if (sensorsListPayload is not null)
                        {
                            ReconcileSensors(db, entity, sensorsListPayload.Data, now);
                        }

                        processedCount++;
                    }
                    catch (ParksolApiException groupEx)
                    {
                        var msg = $"SpaceGroup {groupDto.Id}: {groupEx.Message}";
                        groupErrors.Add(msg);
                        firstErrorCategory ??= groupEx.Category;
                        _logger.LogWarning(
                            "Partial failure synchronizing SpaceGroup {SpaceGroupId}: {ErrorMessage}",
                            groupDto.Id,
                            groupEx.Message);
                    }
                }

                if (opts.ConcentratorSyncEnabled)
                {
                    var (concentratorCount, concentratorErrors, concentratorCategory) =
                        await SyncConcentratorsAsync(db, client, opts, warnings, cancellationToken);
                    syncLog.ConcentratorsProcessed = concentratorCount;
                    groupErrors.AddRange(concentratorErrors);
                    firstErrorCategory ??= concentratorCategory;
                }

                syncLog.CompletedAtUtc = DateTimeOffset.UtcNow;
                syncLog.SpaceGroupsProcessed = processedCount;
                syncLog.Succeeded = groupErrors.Count == 0 || processedCount > 0;
                if (groupErrors.Count > 0 || warnings.Count > 0)
                {
                    syncLog.ErrorMessage = Truncate(string.Join(" | ", groupErrors.Concat(warnings).Take(5)), 2000);
                    syncLog.ErrorCategory = firstErrorCategory?.ToString();
                    if (processedCount == 0)
                    {
                        syncLog.Succeeded = false;
                    }
                }

                await db.SaveChangesAsync(cancellationToken);

                _logger.LogInformation(
                    "Completed Parksol synchronization (Trigger={TriggerSource}, Mode={DataSourceMode}, Succeeded={Succeeded}, GroupsProcessed={GroupsProcessed}).",
                    syncLog.TriggerSource,
                    client.Mode,
                    syncLog.Succeeded,
                    processedCount);

                return new SyncTriggerResultDto(
                    SyncLogId: syncLog.Id,
                    Executed: true,
                    WasAlreadyRunning: false,
                    Succeeded: syncLog.Succeeded,
                    DataSourceMode: client.Mode,
                    SpaceGroupsProcessed: processedCount,
                    StartedAtUtc: syncLog.StartedAtUtc,
                    CompletedAtUtc: syncLog.CompletedAtUtc,
                    ErrorMessage: syncLog.ErrorMessage);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                syncLog.CompletedAtUtc = DateTimeOffset.UtcNow;
                syncLog.Succeeded = false;
                syncLog.ErrorMessage = "Synchronization cancelled.";
                await TrySaveSyncFailureAsync(db);
                throw;
            }
            catch (ParksolApiException apiEx)
            {
                syncLog.CompletedAtUtc = DateTimeOffset.UtcNow;
                syncLog.Succeeded = false;
                syncLog.HttpStatusCode = apiEx.StatusCode.HasValue ? (int)apiEx.StatusCode.Value : null;
                syncLog.ErrorMessage = apiEx.Message;
                syncLog.ErrorCategory = apiEx.Category.ToString();
                await TrySaveSyncFailureAsync(db);

                _logger.LogWarning(
                    "Parksol synchronization failed (Trigger={TriggerSource}, Mode={DataSourceMode}, Category={ErrorCategory}, StatusCode={StatusCode}): {ErrorMessage}",
                    syncLog.TriggerSource,
                    client.Mode,
                    syncLog.ErrorCategory,
                    syncLog.HttpStatusCode,
                    apiEx.Message);

                return new SyncTriggerResultDto(
                    SyncLogId: syncLog.Id,
                    Executed: true,
                    WasAlreadyRunning: false,
                    Succeeded: false,
                    DataSourceMode: client.Mode,
                    SpaceGroupsProcessed: 0,
                    StartedAtUtc: syncLog.StartedAtUtc,
                    CompletedAtUtc: syncLog.CompletedAtUtc,
                    ErrorMessage: apiEx.Message);
            }
            catch (Exception ex)
            {
                syncLog.CompletedAtUtc = DateTimeOffset.UtcNow;
                syncLog.Succeeded = false;
                syncLog.ErrorMessage = "Unexpected error during synchronization.";
                syncLog.ErrorCategory = nameof(ParksolErrorCategory.Unknown);
                await TrySaveSyncFailureAsync(db);

                _logger.LogError(ex, "Unexpected error during Parksol synchronization.");

                return new SyncTriggerResultDto(
                    SyncLogId: syncLog.Id,
                    Executed: true,
                    WasAlreadyRunning: false,
                    Succeeded: false,
                    DataSourceMode: client.Mode,
                    SpaceGroupsProcessed: 0,
                    StartedAtUtc: syncLog.StartedAtUtc,
                    CompletedAtUtc: syncLog.CompletedAtUtc,
                    ErrorMessage: syncLog.ErrorMessage);
            }
        }
        finally
        {
            _isRunning = false;
            _executionLock.Release();
        }
    }

    public async Task<IReadOnlyList<SyncExecutionLogItemDto>> GetRecentSyncLogsAsync(
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ParksolOccupancyDbContext>();

        var clampedTake = Math.Clamp(take, 1, 100);
        return await db.SyncExecutionLogs
            .AsNoTracking()
            .OrderByDescending(x => x.StartedAtUtc)
            .Take(clampedTake)
            .Select(x => new SyncExecutionLogItemDto(
                x.Id,
                x.StartedAtUtc,
                x.CompletedAtUtc,
                x.TriggerSource,
                x.DataSourceMode,
                x.Succeeded,
                x.SpaceGroupsProcessed,
                x.HttpStatusCode,
                x.ErrorMessage))
            .ToListAsync(cancellationToken);
    }

    private static void UpsertSnapshot(
        ParksolOccupancyDbContext db,
        ParksolSpaceGroup groupEntity,
        DateTimeOffset capturedAt,
        ParksolDataSourceMode mode,
        string rawGroupJson,
        ParksolRawPayload<ParksolSpaceGroupStatusDto> statusPayload,
        ParksolRawPayload<ParksolSpaceGroupSensorDetectorsStatusDto>? sensorStatusPayload)
    {
        var snapshot = groupEntity.LatestSnapshot;
        if (snapshot is null)
        {
            snapshot = new SpaceGroupOccupancySnapshot
            {
                ParksolSpaceGroupEntityId = groupEntity.Id,
                ParksolSpaceGroup = groupEntity
            };
            groupEntity.LatestSnapshot = snapshot;
            db.SpaceGroupOccupancySnapshots.Add(snapshot);
        }

        snapshot.CapturedAtUtc = capturedAt;
        snapshot.DataSourceMode = mode;

        snapshot.GroupActive = statusPayload.Data.Active;
        snapshot.Configured = statusPayload.Data.Configured;
        snapshot.OnlySystemRead = statusPayload.Data.OnlySystemRead;
        snapshot.ForDeletion = statusPayload.Data.ForDeletion;
        snapshot.GroupTotalSpaces = statusPayload.Data.TotalSpaces;
        snapshot.GroupFreeSpaces = statusPayload.Data.FreeSpaces;
        snapshot.TotalBufferSpaces = statusPayload.Data.TotalBufferSpaces;
        snapshot.FreeBufferSpaces = statusPayload.Data.FreeBufferSpaces;
        snapshot.LoopTotalSpaces = statusPayload.Data.LoopTotalSpaces;
        snapshot.LoopFreeSpaces = statusPayload.Data.LoopFreeSpaces;
        snapshot.ParkingCount = statusPayload.Data.ParkingCount;

        if (sensorStatusPayload is not null)
        {
            var s = sensorStatusPayload.Data;
            snapshot.HasSensorDetectorsStatus = true;
            snapshot.TotalCount = s.TotalCount;
            snapshot.FreeCount = s.FreeCount;
            snapshot.TotalSensorCount = s.TotalSensorCount;
            snapshot.OccupiedCount = s.OccupiedCount;
            snapshot.ReservedCount = s.ReservedCount;
            snapshot.ParkingTimeExceededCount = s.ParkingTimeExceededCount;
            snapshot.TemperatureExceededCount = s.TemperatureExceededCount;
            snapshot.FailedCount = s.FailedCount;
            snapshot.PotentiallyFailedCount = s.PotentiallyFailedCount;
            snapshot.ClosedCount = s.ClosedCount;
            snapshot.SleepingCount = s.SleepingCount;
            snapshot.EnabledCount = s.EnabledCount;
            snapshot.ActiveCount = s.ActiveCount;
        }
        else
        {
            snapshot.HasSensorDetectorsStatus = false;
            snapshot.TotalCount = null;
            snapshot.FreeCount = null;
            snapshot.TotalSensorCount = null;
            snapshot.OccupiedCount = null;
            snapshot.ReservedCount = null;
            snapshot.ParkingTimeExceededCount = null;
            snapshot.TemperatureExceededCount = null;
            snapshot.FailedCount = null;
            snapshot.PotentiallyFailedCount = null;
            snapshot.ClosedCount = null;
            snapshot.SleepingCount = null;
            snapshot.EnabledCount = null;
            snapshot.ActiveCount = null;
        }

        snapshot.RawSpaceGroupJson = rawGroupJson;
        snapshot.RawSpaceGroupStatusJson = statusPayload.RawJson;
        snapshot.RawSensorDetectorsStatusJson = sensorStatusPayload?.RawJson;
    }

    private static void ReconcileSensors(
        ParksolOccupancyDbContext db,
        ParksolSpaceGroup groupEntity,
        IReadOnlyList<ParksolSensorDetectorDto> incomingSensors,
        DateTimeOffset syncedAt)
    {
        // Composite identity: the same SensorDetector.id under two concentrators is two different sensors.
        var existingByKey = groupEntity.Sensors
            .GroupBy(SpaceGroupOverlapDetector.KeyOf)
            .ToDictionary(g => g.Key, g => g.First());
        var incomingKeys = new HashSet<SensorKey>();

        foreach (var dto in incomingSensors)
        {
            var key = new SensorKey(dto.ConcentratorId, dto.Id);
            if (!incomingKeys.Add(key))
            {
                continue;
            }

            if (!existingByKey.TryGetValue(key, out var sensorEntity))
            {
                sensorEntity = new ParksolSpaceGroupSensor
                {
                    ParksolSpaceGroupEntityId = groupEntity.Id,
                    ParksolSpaceGroup = groupEntity,
                    ParksolSensorDetectorId = dto.Id,
                    ConcentratorId = dto.ConcentratorId
                };
                groupEntity.Sensors.Add(sensorEntity);
                db.ParksolSpaceGroupSensors.Add(sensorEntity);
            }

            sensorEntity.Address = dto.Address;
            sensorEntity.LogicalAddress = dto.LogicalAddress;
            sensorEntity.Description = dto.Description;
            sensorEntity.SensorMode = dto.Mode;
            sensorEntity.SensorType = dto.Type;
            sensorEntity.Active = dto.Active;
            sensorEntity.LastSyncedAtUtc = syncedAt;
        }

        var staleSensors = groupEntity.Sensors
            .Where(s => !incomingKeys.Contains(SpaceGroupOverlapDetector.KeyOf(s)))
            .ToList();

        foreach (var stale in staleSensors)
        {
            groupEntity.Sensors.Remove(stale);
            db.ParksolSpaceGroupSensors.Remove(stale);
        }
    }

    /// <summary>
    /// Reads documented concentrator data. The concentrator list and per-concentrator sensor lists are refreshed on
    /// the inventory interval; each known concentrator's status is read every cycle. A failure here never discards
    /// SpaceGroup data already read in this cycle; it is recorded and the concentrator's status becomes Unknown.
    /// </summary>
    private async Task<(int Processed, List<string> Errors, ParksolErrorCategory? FirstCategory)> SyncConcentratorsAsync(
        ParksolOccupancyDbContext db,
        IParksolApiClient client,
        ParksolOptions opts,
        List<string> warnings,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        ParksolErrorCategory? firstCategory = null;
        var now = DateTimeOffset.UtcNow;

        var concentrators = await db.ParksolConcentrators
            .Include(c => c.Sensors)
            .Where(c => c.ParksolSourceKey == DefaultSourceKey)
            .ToDictionaryAsync(c => c.ParksolConcentratorId, cancellationToken);

        var inventoryDue = _lastConcentratorInventoryAtUtc is null ||
                           now - _lastConcentratorInventoryAtUtc.Value >= TimeSpan.FromMinutes(opts.ConcentratorInventoryRefreshMinutes) ||
                           concentrators.Count == 0;

        if (inventoryDue)
        {
            try
            {
                var listPayload = await client.GetConcentratorsAsync(opts.ListLimit, cancellationToken);
                WarnIfListMayBeTruncated(listPayload.Data.Count, opts.ListLimit, "concentrators", warnings);

                var seen = new HashSet<int>();
                foreach (var dto in listPayload.Data)
                {
                    if (!seen.Add(dto.Id))
                    {
                        continue;
                    }

                    if (!concentrators.TryGetValue(dto.Id, out var entity))
                    {
                        entity = new ParksolConcentrator
                        {
                            ParksolSourceKey = DefaultSourceKey,
                            ParksolConcentratorId = dto.Id,
                            FirstDiscoveredAtUtc = now
                        };
                        db.ParksolConcentrators.Add(entity);
                        concentrators[dto.Id] = entity;
                    }

                    entity.Description = dto.Description;
                    entity.LogicalAddress = dto.LogicalAddress;
                    entity.IpAddress = dto.IpAddress;
                    entity.Port = dto.Port;
                    entity.ConcentratorType = dto.Type;
                    entity.Active = dto.Active;
                    entity.ReportedInLatestInventory = true;
                    entity.DataSourceMode = listPayload.DataSourceMode;
                }

                foreach (var missing in concentrators.Values.Where(c => !seen.Contains(c.ParksolConcentratorId)))
                {
                    missing.ReportedInLatestInventory = false;
                }

                foreach (var entity in concentrators.Values.Where(c => c.ReportedInLatestInventory))
                {
                    try
                    {
                        var sensorsPayload = await client.GetConcentratorSensorDetectorsAsync(
                            entity.ParksolConcentratorId,
                            opts.ListLimit,
                            cancellationToken);
                        WarnIfListMayBeTruncated(
                            sensorsPayload.Data.Count,
                            opts.ListLimit,
                            $"concentrators/{entity.ParksolConcentratorId}/sensordetectors",
                            warnings);
                        ReconcileConcentratorSensors(db, entity, sensorsPayload.Data, now);
                        entity.InventoryReadAtUtc = now;
                    }
                    catch (ParksolApiException ex)
                    {
                        errors.Add($"Concentrator {entity.ParksolConcentratorId} sensors: {ex.Message}");
                        firstCategory ??= ex.Category;
                    }
                }

                _lastConcentratorInventoryAtUtc = now;
            }
            catch (ParksolApiException ex)
            {
                errors.Add($"Concentrator list: {ex.Message}");
                firstCategory ??= ex.Category;
                _logger.LogWarning("Concentrator inventory read failed ({ErrorCategory}): {ErrorMessage}", ex.Category, ex.Message);
            }
        }

        var processed = 0;
        foreach (var entity in concentrators.Values.Where(c => c.ReportedInLatestInventory))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var status = await client.GetConcentratorStatusAsync(entity.ParksolConcentratorId, cancellationToken);
                entity.StatusActive = status.Data.Active;
                entity.StatusServiceMode = status.Data.ServiceMode;
                entity.StatusReadErrorCount = status.Data.ReadErrorCount;
                entity.StatusChangeTimestampUtc = status.Data.ChangeTimestamp;
                entity.StatusReadAtUtc = DateTimeOffset.UtcNow;
                entity.StatusError = null;
                processed++;
            }
            catch (ParksolApiException ex)
            {
                // Keep the previous values for diagnostics but mark them untrusted; health becomes Unknown.
                entity.StatusError = Truncate(ex.Message, 500);
                errors.Add($"Concentrator {entity.ParksolConcentratorId} status: {ex.Message}");
                firstCategory ??= ex.Category;
            }
        }

        return (processed, errors, firstCategory);
    }

    private static void ReconcileConcentratorSensors(
        ParksolOccupancyDbContext db,
        ParksolConcentrator concentrator,
        IReadOnlyList<ParksolSensorDetectorDto> incoming,
        DateTimeOffset syncedAt)
    {
        var existing = concentrator.Sensors
            .GroupBy(s => s.ParksolSensorDetectorId)
            .ToDictionary(g => g.Key, g => g.First());
        var incomingIds = new HashSet<int>();

        foreach (var dto in incoming)
        {
            if (!incomingIds.Add(dto.Id))
            {
                continue;
            }

            if (!existing.TryGetValue(dto.Id, out var sensor))
            {
                sensor = new ParksolConcentratorSensor
                {
                    ConcentratorEntityId = concentrator.Id,
                    Concentrator = concentrator,
                    ParksolSensorDetectorId = dto.Id
                };
                concentrator.Sensors.Add(sensor);
                db.ParksolConcentratorSensors.Add(sensor);
            }

            sensor.Address = dto.Address;
            sensor.LogicalAddress = dto.LogicalAddress;
            sensor.Description = dto.Description;
            sensor.SensorType = dto.Type;
            sensor.SensorMode = dto.Mode;
            sensor.Active = dto.Active;
            sensor.SensorActive = dto.SensorActive;
            sensor.LastSyncedAtUtc = syncedAt;
        }

        foreach (var stale in concentrator.Sensors.Where(s => !incomingIds.Contains(s.ParksolSensorDetectorId)).ToList())
        {
            concentrator.Sensors.Remove(stale);
            db.ParksolConcentratorSensors.Remove(stale);
        }
    }

    private static void WarnIfListMayBeTruncated(int count, int limit, string endpoint, List<string> warnings)
    {
        if (count >= limit)
        {
            warnings.Add($"'{endpoint}' returned {count} items, equal to the requested limit {limit}; the list may be truncated.");
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];

    private static async Task TrySaveSyncFailureAsync(ParksolOccupancyDbContext db)
    {
        try
        {
            await db.SaveChangesAsync(CancellationToken.None);
        }
        catch
        {
            // Never let logging persistence crash the process.
        }
    }
}

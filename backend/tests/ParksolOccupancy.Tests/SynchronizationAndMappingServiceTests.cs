using System.Net;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Application.Contracts;
using ParksolOccupancy.Application.Parksol.Models;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Infrastructure.Parksol;
using ParksolOccupancy.Infrastructure.Persistence;
using ParksolOccupancy.Infrastructure.Services;

namespace ParksolOccupancy.Tests;

public sealed class SynchronizationAndMappingServiceTests : IAsyncLifetime
{
    private SqliteConnection _connection = null!;
    private ServiceProvider _serviceProvider = null!;

    public async Task InitializeAsync()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        await _connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ParksolOccupancyDbContext>(opts => opts.UseSqlite(_connection));
        services.Configure<ParksolOptions>(opts =>
        {
            opts.Mode = ParksolDataSourceMode.Mock;
            opts.SyncIntervalSeconds = 30;
        });
        services.Configure<OccupancyOptions>(opts =>
        {
            opts.ReservedSpacePolicy = ReservedSpacePolicy.ExcludeAndReportSeparately;
        });

        services.AddSingleton<MockParksolApiClient>();
        services.AddScoped<IParksolApiClient>(sp => sp.GetRequiredService<MockParksolApiClient>());
        services.AddSingleton<IParksolSynchronizationService, ParksolSynchronizationService>();
        services.AddScoped<IMappingManagementService, MappingManagementService>();
        services.AddScoped<IOccupancyQueryService, OccupancyQueryService>();

        _serviceProvider = services.BuildServiceProvider();

        await using var scope = _serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ParksolOccupancyDbContext>();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _serviceProvider.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Fact]
    public async Task EndToEnd_SyncMappingAndAggregation_ExcludesUnconfirmedGroups_AndPreventsDoubleCounting()
    {
        var syncService = _serviceProvider.GetRequiredService<IParksolSynchronizationService>();
        var syncResult = await syncService.SynchronizeAsync("UnitTest");

        Assert.True(syncResult.Executed);
        Assert.True(syncResult.Succeeded);
        Assert.Equal(16, syncResult.SpaceGroupsProcessed);

        await using var scope = _serviceProvider.CreateAsyncScope();
        var mappingService = scope.ServiceProvider.GetRequiredService<IMappingManagementService>();
        var queryService = scope.ServiceProvider.GetRequiredService<IOccupancyQueryService>();

        // Verify raw JSON payloads were preserved verbatim for troubleshooting.
        var raw101 = await mappingService.GetSpaceGroupRawTelemetryAsync(101);
        Assert.NotNull(raw101);
        Assert.Contains("\"occupiedCount\":34", raw101!.RawSensorDetectorsStatusJson);
        Assert.Contains("\"totalBufferSpaces\":2", raw101.RawSpaceGroupStatusJson);

        var towerProject = await mappingService.CreateProjectAsync(new SaveProjectRequest
        {
            Code = "PRJ-A",
            Name = "Tower A"
        });
        var floorB1 = await mappingService.CreateFloorAsync(towerProject.Id, new SaveFloorRequest
        {
            Code = "B1",
            Name = "Basement 1",
            DisplayOrder = 1
        });
        var floorB2 = await mappingService.CreateFloorAsync(towerProject.Id, new SaveFloorRequest
        {
            Code = "B2",
            Name = "Basement 2",
            DisplayOrder = 2
        });

        var southProject = await mappingService.CreateProjectAsync(new SaveProjectRequest
        {
            Code = "PRJ-B",
            Name = "South Deck"
        });
        var floorP1 = await mappingService.CreateFloorAsync(southProject.Id, new SaveFloorRequest
        {
            Code = "P1",
            Name = "Deck P1",
            DisplayOrder = 1
        });

        // Confirm ZC-to-floor first: SENSORS groups are counted only when every sensor's concentrator
        // is confirmed for the same floor (RequireConcentratorValidation).
        await mappingService.AssignConcentratorMappingAsync(10, new AssignSpaceGroupMappingRequest
        {
            ParkingFloorId = floorB1.Id,
            Status = MappingConfirmationStatus.Confirmed
        });
        await mappingService.AssignConcentratorMappingAsync(11, new AssignSpaceGroupMappingRequest
        {
            ParkingFloorId = floorB2.Id,
            Status = MappingConfirmationStatus.Confirmed
        });

        // Map 101 as Confirmed (34 occupied, 12 available = 46 operational)
        await mappingService.AssignSpaceGroupMappingAsync(101, new AssignSpaceGroupMappingRequest
        {
            ParkingFloorId = floorB1.Id,
            Status = MappingConfirmationStatus.Confirmed
        });

        // Map 102 as PendingConfirmation initially — MUST NOT be aggregated until confirmed!
        await mappingService.AssignSpaceGroupMappingAsync(102, new AssignSpaceGroupMappingRequest
        {
            ParkingFloorId = floorB2.Id,
            Status = MappingConfirmationStatus.PendingConfirmation
        });

        // Map 202 (Circulation: 42 occupied, 18 available = 60) as Confirmed — NotApplicable validation, still counted.
        await mappingService.AssignSpaceGroupMappingAsync(202, new AssignSpaceGroupMappingRequest
        {
            ParkingFloorId = floorP1.Id,
            Status = MappingConfirmationStatus.Confirmed
        });

        var overviewBeforeConfirm102 = await queryService.GetOverallDashboardAsync();
        Assert.True(overviewBeforeConfirm102.IsMockData);
        Assert.Equal(1, overviewBeforeConfirm102.PendingConfirmationMappingsCount);
        Assert.Equal(13, overviewBeforeConfirm102.UnmappedSpaceGroupsCount); // 109, 201, 301 + 10 ANB floor groups
        Assert.True(overviewBeforeConfirm102.TotalDiscoveredConcentrators >= 4);

        // Only 101 (34/12/46) + 202 (42/18/60) = 76 occupied, 30 available, 106 total!
        Assert.Equal(76, overviewBeforeConfirm102.OverallOccupancy.OccupiedSpaces);
        Assert.Equal(30, overviewBeforeConfirm102.OverallOccupancy.AvailableSpaces);
        Assert.Equal(106, overviewBeforeConfirm102.OverallOccupancy.TotalSpaces);

        // Now confirm 102 (28 occupied, 10 available = 38 operational)
        await mappingService.UpdateMappingStatusAsync(102, new UpdateMappingStatusRequest
        {
            Status = MappingConfirmationStatus.Confirmed
        });

        // Attempting to confirm 109 (VMS display summary sharing sensors 1001 & 2001 with 101 & 102) MUST FAIL!
        await Assert.ThrowsAsync<DomainConflictException>(() =>
            mappingService.AssignSpaceGroupMappingAsync(109, new AssignSpaceGroupMappingRequest
            {
                ParkingFloorId = floorB1.Id,
                Status = MappingConfirmationStatus.Confirmed
            }));

        // Attempting to confirm 301 (forDeletion = true) MUST FAIL!
        await Assert.ThrowsAsync<DomainConflictException>(() =>
            mappingService.AssignSpaceGroupMappingAsync(301, new AssignSpaceGroupMappingRequest
            {
                ParkingFloorId = floorB2.Id,
                Status = MappingConfirmationStatus.Confirmed
            }));

        // Moving SpaceGroup 102 to B1 without moving its ZC (11) makes it CrossFloor and excluded.
        await mappingService.AssignSpaceGroupMappingAsync(102, new AssignSpaceGroupMappingRequest
        {
            ParkingFloorId = floorB1.Id,
            Status = MappingConfirmationStatus.Confirmed
        });

        var towerWhileCrossFloor = await queryService.GetProjectDetailAsync(towerProject.Id);
        Assert.Equal(34, towerWhileCrossFloor!.Occupancy.OccupiedSpaces); // only 101
        Assert.Equal(12, towerWhileCrossFloor.Occupancy.AvailableSpaces);
        var group102 = towerWhileCrossFloor.Floors.SelectMany(f => f.SpaceGroups).Single(g => g.ParksolSpaceGroupId == 102);
        Assert.False(group102.IncludedInTotals);
        Assert.Equal(SpaceGroupValidationStatus.CrossFloor, group102.Validation!.Status);

        // Move ZC 11 with the group so membership matches B1 again.
        await mappingService.AssignConcentratorMappingAsync(11, new AssignSpaceGroupMappingRequest
        {
            ParkingFloorId = floorB1.Id,
            Status = MappingConfirmationStatus.Confirmed
        });

        var towerDetail = await queryService.GetProjectDetailAsync(towerProject.Id);
        Assert.NotNull(towerDetail);
        Assert.Equal(62, towerDetail!.Occupancy.OccupiedSpaces); // 34 + 28
        Assert.Equal(22, towerDetail.Occupancy.AvailableSpaces); // 12 + 10
        Assert.Equal(84, towerDetail.Occupancy.TotalSpaces);
        Assert.Equal(73.81m, towerDetail.Occupancy.OccupancyPercentage);

        var b2Detail = towerDetail.Floors.Single(f => f.Code == "B2");
        Assert.Equal(0, b2Detail.Occupancy.TotalSpaces);
    }

    [Fact]
    public async Task SynchronizeAsync_PreventsOverlappingExecutions_AndPreservesLastSuccessWhenServerUnavailable()
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failWithOutage = false;

        await using var customConnection = new SqliteConnection("Data Source=:memory:");
        await customConnection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ParksolOccupancyDbContext>(opts => opts.UseSqlite(customConnection));
        services.Configure<ParksolOptions>(opts => opts.Mode = ParksolDataSourceMode.Real);
        services.Configure<OccupancyOptions>(_ => { });
        services.AddScoped<IParksolApiClient>(_ => new ControlledStubParksolClient(
            onGetSpaceGroups: async ct =>
            {
                if (failWithOutage)
                {
                    throw new ParksolApiException(
                        "Parksol server temporarily unavailable.",
                        "spacegroups",
                        HttpStatusCode.ServiceUnavailable,
                        isTransient: true);
                }

                entered.TrySetResult();
                await gate.Task.WaitAsync(ct);
                return new ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>(
                    Array.Empty<ParksolSpaceGroupDto>(),
                    "[]",
                    ParksolDataSourceMode.Real,
                    HttpStatusCode.NoContent);
            }));
        services.AddSingleton<IParksolSynchronizationService, ParksolSynchronizationService>();
        services.AddScoped<IOccupancyQueryService, OccupancyQueryService>();

        await using var provider = services.BuildServiceProvider();
        await using (var initScope = provider.CreateAsyncScope())
        {
            await initScope.ServiceProvider.GetRequiredService<ParksolOccupancyDbContext>().Database.EnsureCreatedAsync();
        }

        var syncService = provider.GetRequiredService<IParksolSynchronizationService>();

        // 1. Start first sync and hold it inside GetSpaceGroupsAsync
        var firstSyncTask = syncService.SynchronizeAsync("Scheduled");
        await entered.Task;

        // 2. Concurrent manual sync must NOT overlap — returns WasAlreadyRunning = true immediately
        var overlappingSync = await syncService.SynchronizeAsync("Manual");
        Assert.False(overlappingSync.Executed);
        Assert.True(overlappingSync.WasAlreadyRunning);

        gate.SetResult();
        var firstCompleted = await firstSyncTask;
        Assert.True(firstCompleted.Succeeded);

        // 3. Simulate temporary Parksol outage — must NOT throw, and must preserve LastSuccessfulSyncAtUtc!
        failWithOutage = true;
        var failedSync = await syncService.SynchronizeAsync("Scheduled");
        Assert.True(failedSync.Executed);
        Assert.False(failedSync.Succeeded);

        await using var queryScope = provider.CreateAsyncScope();
        var queryService = queryScope.ServiceProvider.GetRequiredService<IOccupancyQueryService>();
        var status = await queryService.GetSyncStatusSummaryAsync();

        Assert.False(status.IsConnected);
        Assert.NotNull(status.LastSuccessfulSyncAtUtc);
        Assert.True(Math.Abs((firstCompleted.CompletedAtUtc!.Value - status.LastSuccessfulSyncAtUtc!.Value).TotalMilliseconds) < 5);
        Assert.Contains("temporarily unavailable", status.LastSyncError);
    }

    private sealed class ControlledStubParksolClient(
        Func<CancellationToken, Task<ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>>> onGetSpaceGroups)
        : IParksolApiClient
    {
        public ParksolDataSourceMode Mode => ParksolDataSourceMode.Real;

        public Task<ParksolRawPayload<ParksolApiResponseDto>> TestConnectionAsync(CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>> GetSpaceGroupsAsync(
            string? description = null,
            string? type = null,
            int? limit = null,
            CancellationToken cancellationToken = default) =>
            onGetSpaceGroups(cancellationToken);

        public Task<ParksolRawPayload<ParksolSpaceGroupDto>> GetSpaceGroupByIdAsync(int spaceGroupId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ParksolRawPayload<ParksolSpaceGroupStatusDto>> GetSpaceGroupStatusAsync(int spaceGroupId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ParksolRawPayload<ParksolSpaceGroupSensorDetectorsStatusDto>> GetSpaceGroupSensorDetectorsStatusAsync(int spaceGroupId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetSpaceGroupSensorDetectorsAsync(int spaceGroupId, int? limit = null, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ParksolRawPayload<IReadOnlyList<ParksolConcentratorDto>>> GetConcentratorsAsync(int? limit = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ParksolRawPayload<IReadOnlyList<ParksolConcentratorDto>>(
                Array.Empty<ParksolConcentratorDto>(), "[]", ParksolDataSourceMode.Real, System.Net.HttpStatusCode.NoContent));

        public Task<ParksolRawPayload<ParksolConcentratorStatusDto>> GetConcentratorStatusAsync(int concentratorId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetConcentratorSensorDetectorsAsync(int concentratorId, int? limit = null, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();

        public Task<ParksolRawPayload<ParksolSensorDetectorStatusDto>> GetSensorDetectorStatusAsync(int concentratorId, int sensorDetectorId, CancellationToken cancellationToken = default) =>
            throw new NotImplementedException();
    }
}

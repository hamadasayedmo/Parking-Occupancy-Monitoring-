using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Api.Security;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Services;

namespace ParksolOccupancy.Api.Controllers;

/// <summary>
/// Every action here calls the Parksol system directly (in Real mode: production), so access is
/// restricted to administrators to prevent unauthenticated callers from generating upstream load.
/// </summary>
[ApiController]
[Route("api/parksol-diagnostics")]
[RequireAdminApiKey]
public sealed class ParksolDiagnosticsController : ControllerBase
{
    private readonly IParksolApiClient _parksolClient;
    private readonly IOptionsMonitor<ParksolOptions> _optionsMonitor;

    public ParksolDiagnosticsController(
        IParksolApiClient parksolClient,
        IOptionsMonitor<ParksolOptions> optionsMonitor)
    {
        _parksolClient = parksolClient;
        _optionsMonitor = optionsMonitor;
    }

    /// <summary>
    /// Verifies current Parksol mode (Mock vs Real) and tests upstream API connectivity via GET /tests.
    /// Never exposes credentials.
    /// </summary>
    [HttpGet("status")]
    public async Task<IActionResult> GetIntegrationStatus(CancellationToken cancellationToken)
    {
        var opts = _optionsMonitor.CurrentValue;
        var testPayload = await _parksolClient.TestConnectionAsync(cancellationToken);

        return Ok(new
        {
            dataSourceMode = _parksolClient.Mode,
            isMockData = _parksolClient.Mode == ParksolDataSourceMode.Mock,
            syncIntervalSeconds = opts.SyncIntervalSeconds,
            requestTimeoutSeconds = opts.RequestTimeoutSeconds,
            parksolTestStatus = testPayload.Data.Status,
            parksolMessage = testPayload.Data.Message,
            checkedAtUtc = DateTimeOffset.UtcNow
        });
    }

    /// <summary>
    /// Retrieves raw discovered Parksol space groups along with their calculated occupancy preview
    /// and sensor-overlap warnings (without aggregating into projects/floors until mapped and confirmed).
    /// </summary>
    [HttpGet("spacegroups-preview")]
    public async Task<IActionResult> GetDiscoveredSpaceGroupsPreview(CancellationToken cancellationToken)
    {
        var groupsResponse = await _parksolClient.GetSpaceGroupsAsync(cancellationToken: cancellationToken);
        var domainGroups = new List<ParksolSpaceGroup>();
        var previews = new List<object>();

        foreach (var dto in groupsResponse.Data)
        {
            var groupStatus = await _parksolClient.GetSpaceGroupStatusAsync(dto.Id, cancellationToken);
            var groupType = dto.ToDomainSpaceGroupType();
            var sensorsStatus = groupType == ParksolSpaceGroupType.Sensors
                ? await _parksolClient.GetSpaceGroupSensorDetectorsStatusAsync(dto.Id, cancellationToken)
                : null;
            var detectors = groupType == ParksolSpaceGroupType.Sensors
                ? await _parksolClient.GetSpaceGroupSensorDetectorsAsync(dto.Id, cancellationToken: cancellationToken)
                : null;

            var domainGroup = new ParksolSpaceGroup
            {
                ParksolSpaceGroupId = dto.Id,
                Description = dto.Description,
                LogicalAddress = dto.LogicalAddress,
                SpaceGroupType = groupType,
                Active = dto.Active,
                ReportedTotalSpaces = dto.TotalSpaces,
                DataSourceMode = groupsResponse.DataSourceMode,
                Sensors = (detectors?.Data ?? [])
                    .Select(s => new ParksolSpaceGroupSensor
                    {
                        ParksolSensorDetectorId = s.Id,
                        ConcentratorId = s.ConcentratorId,
                        Address = s.Address,
                        LogicalAddress = s.LogicalAddress,
                        Description = s.Description,
                        SensorMode = s.Mode,
                        SensorType = s.Type,
                        Active = s.Active
                    })
                    .ToList()
            };

            var snapshot = new SpaceGroupOccupancySnapshot
            {
                DataSourceMode = groupsResponse.DataSourceMode,
                GroupActive = groupStatus.Data.Active,
                Configured = groupStatus.Data.Configured,
                OnlySystemRead = groupStatus.Data.OnlySystemRead,
                ForDeletion = groupStatus.Data.ForDeletion,
                GroupTotalSpaces = groupStatus.Data.TotalSpaces,
                GroupFreeSpaces = groupStatus.Data.FreeSpaces,
                TotalBufferSpaces = groupStatus.Data.TotalBufferSpaces,
                FreeBufferSpaces = groupStatus.Data.FreeBufferSpaces,
                LoopTotalSpaces = groupStatus.Data.LoopTotalSpaces,
                LoopFreeSpaces = groupStatus.Data.LoopFreeSpaces,
                ParkingCount = groupStatus.Data.ParkingCount,
                HasSensorDetectorsStatus = sensorsStatus is not null,
                TotalCount = sensorsStatus?.Data.TotalCount,
                FreeCount = sensorsStatus?.Data.FreeCount,
                TotalSensorCount = sensorsStatus?.Data.TotalSensorCount,
                OccupiedCount = sensorsStatus?.Data.OccupiedCount,
                ReservedCount = sensorsStatus?.Data.ReservedCount,
                ParkingTimeExceededCount = sensorsStatus?.Data.ParkingTimeExceededCount,
                TemperatureExceededCount = sensorsStatus?.Data.TemperatureExceededCount,
                FailedCount = sensorsStatus?.Data.FailedCount,
                PotentiallyFailedCount = sensorsStatus?.Data.PotentiallyFailedCount,
                ClosedCount = sensorsStatus?.Data.ClosedCount,
                SleepingCount = sensorsStatus?.Data.SleepingCount,
                EnabledCount = sensorsStatus?.Data.EnabledCount,
                ActiveCount = sensorsStatus?.Data.ActiveCount
            };

            domainGroups.Add(domainGroup);
            var calculated = OccupancyCalculator.CalculateForSpaceGroup(domainGroup, snapshot);

            previews.Add(new
            {
                parksolSpaceGroupId = dto.Id,
                description = dto.Description,
                logicalAddress = dto.LogicalAddress,
                type = groupType,
                active = dto.Active,
                forDeletion = groupStatus.Data.ForDeletion,
                mappingStatus = MappingConfirmationStatus.PendingConfirmation,
                calculatedOccupancy = calculated
            });
        }

        var sensorOverlaps = SpaceGroupOverlapDetector.FindSensorOverlaps(domainGroups);

        return Ok(new
        {
            dataSourceMode = groupsResponse.DataSourceMode,
            isMockData = groupsResponse.DataSourceMode == ParksolDataSourceMode.Mock,
            notice = "Unmapped space groups are shown for discovery only and are NOT aggregated until an administrator confirms project/floor mappings.",
            spaceGroups = previews,
            detectedSensorOverlaps = sensorOverlaps
        });
    }
}

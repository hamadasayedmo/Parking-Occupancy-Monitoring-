using Microsoft.EntityFrameworkCore;
using ParksolOccupancy.Application.Contracts;
using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Services;
using ParksolOccupancy.Infrastructure.Persistence;

namespace ParksolOccupancy.Infrastructure.Services;

/// <summary>
/// Concentrators, their floor assignments and their health, loaded once per request so the dashboard
/// and the admin screens apply exactly the same validation and health rules.
/// </summary>
internal sealed class ConcentratorContext
{
    private const string DefaultSourceKey = "default";

    private readonly Dictionary<int, ControllerHealth> _health;

    private ConcentratorContext(
        IReadOnlyList<ParksolConcentrator> concentrators,
        DateTimeOffset now,
        TimeSpan staleAfter)
    {
        Concentrators = concentrators;
        Assignments = concentrators
            .Where(c => c.Mapping is not null)
            .ToDictionary(
                c => c.ParksolConcentratorId,
                c => new ConcentratorFloorAssignment(c.Mapping!.ParkingFloorId, c.Mapping.Status));
        _health = concentrators.ToDictionary(
            c => c.ParksolConcentratorId,
            c => ControllerHealthEvaluator.Evaluate(c, now, staleAfter));
    }

    public IReadOnlyList<ParksolConcentrator> Concentrators { get; }
    public IReadOnlyDictionary<int, ConcentratorFloorAssignment> Assignments { get; }

    public ControllerHealth HealthOf(ParksolConcentrator concentrator) => _health[concentrator.ParksolConcentratorId];

    /// <summary>A controller status reading older than this is no longer trusted.</summary>
    public static TimeSpan StaleAfter(int syncIntervalSeconds) =>
        TimeSpan.FromSeconds(Math.Max(3 * Math.Max(syncIntervalSeconds, 1), 90));

    public static async Task<ConcentratorContext> LoadAsync(
        ParksolOccupancyDbContext db,
        int syncIntervalSeconds,
        CancellationToken cancellationToken)
    {
        var concentrators = await db.ParksolConcentrators
            .AsNoTracking()
            .Include(c => c.Sensors)
            .Include(c => c.Mapping)
                .ThenInclude(m => m!.ParkingFloor)
                    .ThenInclude(f => f!.ParkingProject)
            .Where(c => c.ParksolSourceKey == DefaultSourceKey)
            .OrderBy(c => c.ParksolConcentratorId)
            .ToListAsync(cancellationToken);

        return new ConcentratorContext(concentrators, DateTimeOffset.UtcNow, StaleAfter(syncIntervalSeconds));
    }

    public static SpaceGroupValidationDto ToDto(SpaceGroupValidationResult result) =>
        new(result.Status, result.ConcentratorIds, result.Reasons);

    /// <summary>
    /// Controller health for one floor. <paramref name="countedGroups"/> are the SpaceGroups actually included in
    /// the floor's totals; sensors on the floor's confirmed controllers that none of them contain are "uncovered".
    /// </summary>
    public FloorControllerSummaryDto SummarizeFloor(Guid floorId, IEnumerable<ParksolSpaceGroup> countedGroups)
    {
        var floorControllers = Concentrators
            .Where(c => c.Mapping is not null && c.Mapping.ParkingFloorId == floorId)
            .ToList();

        var confirmed = floorControllers
            .Where(c => c.Mapping!.Status == MappingConfirmationStatus.Confirmed)
            .ToList();

        var countedKeys = countedGroups
            .SelectMany(g => g.Sensors)
            .Select(SpaceGroupOverlapDetector.KeyOf)
            .ToHashSet();

        int available = 0, unavailable = 0, unknown = 0, inventory = 0, offline = 0, inactiveSensors = 0, uncovered = 0;
        foreach (var controller in confirmed)
        {
            var health = HealthOf(controller);
            var sensorCount = controller.Sensors.Count;
            inventory += sensorCount;
            inactiveSensors += controller.Sensors.Count(s => !s.SensorActive);

            switch (health)
            {
                case ControllerHealth.Available:
                    available++;
                    break;
                case ControllerHealth.Unknown:
                    unknown++;
                    offline += sensorCount;
                    break;
                default:
                    unavailable++;
                    offline += sensorCount;
                    break;
            }

            if (controller.InventoryReadAtUtc is not null)
            {
                uncovered += controller.Sensors.Count(s =>
                    !countedKeys.Contains(new SensorKey(controller.ParksolConcentratorId, s.ParksolSensorDetectorId)));
            }
        }

        var items = floorControllers
            .Select(c => new ControllerHealthItemDto(
                c.ParksolConcentratorId,
                c.Description,
                c.IpAddress,
                HealthOf(c),
                c.Sensors.Count,
                c.Mapping!.Status))
            .ToList();

        return new FloorControllerSummaryDto(
            ConfirmedControllerCount: confirmed.Count,
            PendingControllerCount: floorControllers.Count(c => c.Mapping!.Status == MappingConfirmationStatus.PendingConfirmation),
            AvailableControllerCount: available,
            UnavailableControllerCount: unavailable,
            UnknownControllerCount: unknown,
            InventorySensorCount: inventory,
            SensorsOfflineOrUnknown: offline,
            InactiveSensorCount: inactiveSensors,
            UncoveredSensorCount: uncovered,
            IsDegraded: unavailable + unknown > 0,
            Controllers: items);
    }

    public static FloorControllerSummaryDto Combine(IEnumerable<FloorControllerSummaryDto> floors)
    {
        var list = floors.ToList();
        return new FloorControllerSummaryDto(
            ConfirmedControllerCount: list.Sum(f => f.ConfirmedControllerCount),
            PendingControllerCount: list.Sum(f => f.PendingControllerCount),
            AvailableControllerCount: list.Sum(f => f.AvailableControllerCount),
            UnavailableControllerCount: list.Sum(f => f.UnavailableControllerCount),
            UnknownControllerCount: list.Sum(f => f.UnknownControllerCount),
            InventorySensorCount: list.Sum(f => f.InventorySensorCount),
            SensorsOfflineOrUnknown: list.Sum(f => f.SensorsOfflineOrUnknown),
            InactiveSensorCount: list.Sum(f => f.InactiveSensorCount),
            UncoveredSensorCount: list.Sum(f => f.UncoveredSensorCount),
            IsDegraded: list.Any(f => f.IsDegraded),
            Controllers: list.SelectMany(f => f.Controllers).ToList());
    }
}

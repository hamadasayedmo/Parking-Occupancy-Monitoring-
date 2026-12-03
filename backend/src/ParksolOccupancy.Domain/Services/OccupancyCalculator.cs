using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Models;

namespace ParksolOccupancy.Domain.Services;

/// <summary>
/// Pure domain service calculating parking occupancy while strictly separating
/// failed, reserved, closed, sleeping, and buffer spaces from operational totals.
/// </summary>
public static class OccupancyCalculator
{
    public static OccupancyMetrics CalculateForSpaceGroup(
        ParksolSpaceGroup spaceGroup,
        SpaceGroupOccupancySnapshot? snapshot,
        ReservedSpacePolicy reservedSpacePolicy = ReservedSpacePolicy.ExcludeAndReportSeparately)
    {
        ArgumentNullException.ThrowIfNull(spaceGroup);

        if (snapshot is null)
        {
            return OccupancyMetrics.NonOperational(
                new SpecialSpaceBreakdown(ReportedGroupTotalSpaces: Math.Max(0, spaceGroup.ReportedTotalSpaces)),
                "No occupancy snapshot has been synchronized yet.");
        }

        var notes = new List<string>();

        if (!spaceGroup.Active || !snapshot.GroupActive)
        {
            notes.Add("Space group is marked inactive in Parksol.");
        }

        if (!snapshot.Configured)
        {
            notes.Add("Space group is marked unconfigured in Parksol.");
        }

        if (snapshot.ForDeletion)
        {
            notes.Add("Space group is marked for deletion in Parksol.");
        }

        var specialBreakdown = BuildSpecialBreakdown(snapshot);

        // If inactive, unconfigured, or marked for deletion, do not count toward operational totals.
        if (!spaceGroup.Active || !snapshot.GroupActive || !snapshot.Configured || snapshot.ForDeletion)
        {
            return OccupancyMetrics.NonOperational(specialBreakdown, notes.ToArray());
        }

        // Primary calculation path for SENSORS groups (or whenever SpaceGroupSensorDetectorsStatus is present with detectors):
        // Uses explicit occupiedCount and freeCount from GET /spacegroups/{id}/sensordetectors/status.
        // Failed, closed, sleeping, and buffer spaces are NEVER silently folded into free or occupied.
        if (snapshot.HasSensorDetectorsStatus &&
            snapshot.OccupiedCount.HasValue &&
            snapshot.FreeCount.HasValue &&
            (spaceGroup.SpaceGroupType == ParksolSpaceGroupType.Sensors || (snapshot.TotalCount ?? 0) > 0))
        {
            var rawOccupied = Math.Max(0, snapshot.OccupiedCount.Value);
            var available = Math.Max(0, snapshot.FreeCount.Value);
            var reserved = Math.Max(0, snapshot.ReservedCount ?? 0);

            var occupied = reservedSpacePolicy == ReservedSpacePolicy.CountAsOccupiedCapacity
                ? rawOccupied + reserved
                : rawOccupied;

            var total = occupied + available;
            var percentage = CalculatePercentage(occupied, total);

            if (reserved > 0 && reservedSpacePolicy == ReservedSpacePolicy.CountAsOccupiedCapacity)
            {
                notes.Add(
                    $"Configured policy CountAsOccupiedCapacity included {reserved} reserved space(s) in occupied/total capacity.");
            }

            if (snapshot.TotalCount.HasValue && snapshot.TotalCount.Value != total)
            {
                notes.Add(
                    $"Sensor detector totalCount ({snapshot.TotalCount.Value}) differs from operational total ({total}); " +
                    "non-standard detectors (failed/reserved/closed/sleeping/disabled) are reported separately.");
            }

            if (snapshot.TotalBufferSpaces > 0)
            {
                notes.Add(
                    $"Group reports {snapshot.TotalBufferSpaces} totalBufferSpaces ({snapshot.FreeBufferSpaces} freeBufferSpaces), kept separate from sensor occupancy totals.");
            }

            return new OccupancyMetrics(
                OccupiedSpaces: occupied,
                AvailableSpaces: available,
                TotalSpaces: total,
                OccupancyPercentage: percentage,
                IsOperational: true,
                CalculationSource: OccupancyCalculationSource.SensorDetectorsStatus,
                SpecialSpaces: specialBreakdown,
                DiagnosticNotes: notes);
        }

        // Documented CIRCULATION groups use loopTotalSpaces / loopFreeSpaces / parkingCount in SpaceGroupStatus.
        if (spaceGroup.SpaceGroupType == ParksolSpaceGroupType.Circulation &&
            snapshot.LoopTotalSpaces.HasValue &&
            snapshot.LoopFreeSpaces.HasValue &&
            snapshot.LoopTotalSpaces.Value >= snapshot.LoopFreeSpaces.Value)
        {
            var available = Math.Max(0, snapshot.LoopFreeSpaces.Value);
            var occupied = Math.Max(0, snapshot.LoopTotalSpaces.Value - available);
            var total = occupied + available;

            notes.Add("Calculated from CIRCULATION group loopTotalSpaces and loopFreeSpaces (buffer spaces excluded).");

            return new OccupancyMetrics(
                OccupiedSpaces: occupied,
                AvailableSpaces: available,
                TotalSpaces: total,
                OccupancyPercentage: CalculatePercentage(occupied, total),
                IsOperational: true,
                CalculationSource: OccupancyCalculationSource.SpaceGroupStatusCirculation,
                SpecialSpaces: specialBreakdown,
                DiagnosticNotes: notes);
        }

        // Documented COUNTERS / CAMERAS fallback using SpaceGroupStatus totalSpaces and freeSpaces
        // when totalSpaces >= freeSpaces >= 0. Buffer spaces remain strictly separate.
        if (snapshot.GroupTotalSpaces >= 0 &&
            snapshot.GroupFreeSpaces >= 0 &&
            snapshot.GroupTotalSpaces >= snapshot.GroupFreeSpaces)
        {
            var available = snapshot.GroupFreeSpaces;
            var occupied = snapshot.GroupTotalSpaces - snapshot.GroupFreeSpaces;
            var total = occupied + available;

            notes.Add("Calculated from SpaceGroupStatus totalSpaces and freeSpaces (sensor-detector breakdown unavailable; buffer spaces excluded).");

            return new OccupancyMetrics(
                OccupiedSpaces: occupied,
                AvailableSpaces: available,
                TotalSpaces: total,
                OccupancyPercentage: CalculatePercentage(occupied, total),
                IsOperational: true,
                CalculationSource: OccupancyCalculationSource.SpaceGroupStatusCounters,
                SpecialSpaces: specialBreakdown,
                DiagnosticNotes: notes);
        }

        notes.Add("Source data contains inconsistent counts (freeSpaces exceeds totalSpaces or negative values); excluded from operational calculation.");
        return OccupancyMetrics.NonOperational(specialBreakdown, notes.ToArray());
    }

    /// <summary>
    /// Aggregates multiple already-validated, confirmed, non-overlapping metrics into a floor, project, or system rollup.
    /// </summary>
    public static OccupancyMetrics Aggregate(IEnumerable<OccupancyMetrics> items)
    {
        var list = items.ToList();
        var operational = list.Where(x => x.IsOperational).ToList();

        var occupied = operational.Sum(x => x.OccupiedSpaces);
        var available = operational.Sum(x => x.AvailableSpaces);
        var total = occupied + available;
        var percentage = CalculatePercentage(occupied, total);

        var sources = operational
            .Select(x => x.CalculationSource)
            .Distinct()
            .ToList();

        var source = sources.Count switch
        {
            0 => OccupancyCalculationSource.None,
            1 => sources[0],
            _ => OccupancyCalculationSource.SensorDetectorsStatus
        };

        var notes = list
            .SelectMany(x => x.DiagnosticNotes)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        return new OccupancyMetrics(
            OccupiedSpaces: occupied,
            AvailableSpaces: available,
            TotalSpaces: total,
            OccupancyPercentage: percentage,
            IsOperational: operational.Count > 0,
            CalculationSource: source,
            SpecialSpaces: SpecialSpaceBreakdown.Sum(list.Select(x => x.SpecialSpaces)),
            DiagnosticNotes: notes);
    }

    public static decimal CalculatePercentage(int occupiedSpaces, int totalSpaces)
    {
        if (totalSpaces <= 0 || occupiedSpaces <= 0)
        {
            return 0m;
        }

        return Math.Round((decimal)occupiedSpaces / totalSpaces * 100m, 2, MidpointRounding.AwayFromZero);
    }

    private static SpecialSpaceBreakdown BuildSpecialBreakdown(SpaceGroupOccupancySnapshot snapshot)
    {
        var totalDetectors = snapshot.TotalCount;
        var disabledDetectors = totalDetectors.HasValue && snapshot.EnabledCount.HasValue
            ? Math.Max(0, totalDetectors.Value - snapshot.EnabledCount.Value)
            : 0;
        var inactiveDetectors = totalDetectors.HasValue && snapshot.ActiveCount.HasValue
            ? Math.Max(0, totalDetectors.Value - snapshot.ActiveCount.Value)
            : 0;

        return new SpecialSpaceBreakdown(
            FailedCount: Math.Max(0, snapshot.FailedCount ?? 0),
            PotentiallyFailedCount: Math.Max(0, snapshot.PotentiallyFailedCount ?? 0),
            ReservedCount: Math.Max(0, snapshot.ReservedCount ?? 0),
            ClosedCount: Math.Max(0, snapshot.ClosedCount ?? 0),
            SleepingCount: Math.Max(0, snapshot.SleepingCount ?? 0),
            DisabledDetectorCount: disabledDetectors,
            InactiveDetectorCount: inactiveDetectors,
            TotalBufferSpaces: Math.Max(0, snapshot.TotalBufferSpaces),
            FreeBufferSpaces: Math.Max(0, snapshot.FreeBufferSpaces),
            ReportedGroupTotalSpaces: Math.Max(0, snapshot.GroupTotalSpaces),
            TotalDetectorCount: totalDetectors);
    }
}

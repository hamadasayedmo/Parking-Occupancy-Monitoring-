namespace ParksolOccupancy.Domain.Models;

/// <summary>
/// Identifies which documented Parksol endpoint fields supplied the operational occupancy calculation.
/// </summary>
public enum OccupancyCalculationSource
{
    None = 0,
    SensorDetectorsStatus = 1,
    SpaceGroupStatusCounters = 2,
    SpaceGroupStatusCirculation = 3
}

/// <summary>
/// Explicitly surfaces non-standard space and detector categories reported by Parksol
/// so they are NEVER silently treated as free or occupied.
/// </summary>
public sealed record SpecialSpaceBreakdown(
    int FailedCount = 0,
    int PotentiallyFailedCount = 0,
    int ReservedCount = 0,
    int ClosedCount = 0,
    int SleepingCount = 0,
    int DisabledDetectorCount = 0,
    int InactiveDetectorCount = 0,
    int TotalBufferSpaces = 0,
    int FreeBufferSpaces = 0,
    int ReportedGroupTotalSpaces = 0,
    int? TotalDetectorCount = null)
{
    public static SpecialSpaceBreakdown Empty { get; } = new();

    public static SpecialSpaceBreakdown Sum(IEnumerable<SpecialSpaceBreakdown> items)
    {
        var list = items.ToList();
        var anyDetectorTotals = list.Any(x => x.TotalDetectorCount.HasValue);

        return new SpecialSpaceBreakdown(
            FailedCount: list.Sum(x => x.FailedCount),
            PotentiallyFailedCount: list.Sum(x => x.PotentiallyFailedCount),
            ReservedCount: list.Sum(x => x.ReservedCount),
            ClosedCount: list.Sum(x => x.ClosedCount),
            SleepingCount: list.Sum(x => x.SleepingCount),
            DisabledDetectorCount: list.Sum(x => x.DisabledDetectorCount),
            InactiveDetectorCount: list.Sum(x => x.InactiveDetectorCount),
            TotalBufferSpaces: list.Sum(x => x.TotalBufferSpaces),
            FreeBufferSpaces: list.Sum(x => x.FreeBufferSpaces),
            ReportedGroupTotalSpaces: list.Sum(x => x.ReportedGroupTotalSpaces),
            TotalDetectorCount: anyDetectorTotals ? list.Sum(x => x.TotalDetectorCount ?? 0) : null);
    }
}

/// <summary>
/// Core occupancy statistics calculated according to documented business rules:
/// OccupiedSpaces = Number of occupied spaces
/// AvailableSpaces = Number of available spaces
/// TotalSpaces = OccupiedSpaces + AvailableSpaces (where source data supports this calculation)
/// OccupancyPercentage = OccupiedSpaces / TotalSpaces * 100
/// </summary>
public sealed record OccupancyMetrics(
    int OccupiedSpaces,
    int AvailableSpaces,
    int TotalSpaces,
    decimal OccupancyPercentage,
    bool IsOperational,
    OccupancyCalculationSource CalculationSource,
    SpecialSpaceBreakdown SpecialSpaces,
    IReadOnlyList<string> DiagnosticNotes)
{
    public static OccupancyMetrics NonOperational(
        SpecialSpaceBreakdown specialSpaces,
        params string[] reasons) =>
        new(
            OccupiedSpaces: 0,
            AvailableSpaces: 0,
            TotalSpaces: 0,
            OccupancyPercentage: 0m,
            IsOperational: false,
            CalculationSource: OccupancyCalculationSource.None,
            SpecialSpaces: specialSpaces,
            DiagnosticNotes: reasons);
}

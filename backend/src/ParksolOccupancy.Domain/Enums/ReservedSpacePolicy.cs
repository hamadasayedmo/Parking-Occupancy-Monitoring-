namespace ParksolOccupancy.Domain.Enums;

/// <summary>
/// Configurable business policy for how Parksol reserved sensor detectors (reservedCount)
/// are handled in operational occupancy calculations.
/// </summary>
public enum ReservedSpacePolicy
{
    /// <summary>
    /// Default safe behavior: keep reservedCount strictly excluded from OccupiedSpaces and AvailableSpaces,
    /// reporting it separately in SpecialSpaceBreakdown.ReservedCount.
    /// </summary>
    ExcludeAndReportSeparately = 0,

    /// <summary>
    /// Optional business rule: treat reserved bays as unavailable capacity by adding reservedCount
    /// to OccupiedSpaces (and TotalSpaces), while still surfacing ReservedCount and a diagnostic note.
    /// </summary>
    CountAsOccupiedCapacity = 1
}

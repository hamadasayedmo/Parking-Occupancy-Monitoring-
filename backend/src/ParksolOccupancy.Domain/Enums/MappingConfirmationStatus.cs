namespace ParksolOccupancy.Domain.Enums;

/// <summary>
/// Administrator review state for associating a Parksol SpaceGroup with an internal floor/area.
/// Only Confirmed mappings are aggregated into floor, project, and overall statistics.
/// </summary>
public enum MappingConfirmationStatus
{
    PendingConfirmation = 0,
    Confirmed = 1,
    Excluded = 2
}

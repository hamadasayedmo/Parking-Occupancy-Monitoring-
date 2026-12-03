using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Application.Configuration;

public sealed class OccupancyOptions
{
    public const string SectionName = "Occupancy";

    /// <summary>
    /// Controls whether reservedCount is kept strictly separate (default) or counted as occupied capacity.
    /// </summary>
    public ReservedSpacePolicy ReservedSpacePolicy { get; set; } = ReservedSpacePolicy.ExcludeAndReportSeparately;

    /// <summary>
    /// When true AND Parksol:Mode == Mock, seeds sample internal projects/floors on an empty database
    /// so the dashboard can be demonstrated immediately without touching production.
    /// Ignored whenever Parksol:Mode == Real.
    /// </summary>
    public bool SeedDemoProjectsInMockMode { get; set; } = true;

    /// <summary>
    /// RequireConcentratorValidation (default): a confirmed SENSORS SpaceGroup is counted only if all its sensors
    /// belong to concentrators (ZCs) confirmed for the same floor. Legacy: count every confirmed mapping as before.
    /// </summary>
    public SpaceGroupValidationMode SpaceGroupValidationMode { get; set; } = SpaceGroupValidationMode.RequireConcentratorValidation;
}

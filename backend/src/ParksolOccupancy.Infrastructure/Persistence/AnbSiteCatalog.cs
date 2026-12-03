namespace ParksolOccupancy.Infrastructure.Persistence;

/// <summary>
/// ANB floors and the Parksol SpaceGroup used as the floor total (parent group, not zone A/B)
/// so occupancy is not double-counted.
/// </summary>
internal static class AnbSiteCatalog
{
    public const string ProjectCode = "PRJ-ANB";
    public const string ProjectName = "ANB";

    public sealed record FloorDef(
        string Code,
        string Name,
        int DisplayOrder,
        int? SpaceGroupId,
        int TotalSpaces,
        int FreeSpaces,
        int? ConcentratorId,
        string? ConcentratorName);

    public static readonly FloorDef[] Floors =
    [
        new("F1", "1st Floor", 1, 1632, 36, 14, 784, "ZC1"),
        new("F2", "2nd Floor", 2, 1633, 43, 16, 737, "ZC3"),
        new("F3", "3rd Floor", 3, 1634, 43, 17, 914, "ZC4"),
        new("F4", "4th Floor", 4, 1635, 43, 15, 851, "ZC5"),
        new("F5", "5th Floor", 5, 1636, 43, 18, 1267, "ZC6"),
        new("GF", "Ground Floor", 6, null, 0, 0, null, null),
        new("B1", "B1", 7, 1639, 72, 28, 1014, "ZC8"),
        new("B2", "B2", 8, 1640, 78, 30, 1061, "ZC9"),
        new("B3", "B3", 9, 1641, 78, 32, 1124, "ZC10"),
        new("B4", "B4", 10, 1642, 81, 29, 1221, "ZC11"),
        new("RF", "Roof", 11, 1637, 23, 9, 1270, "ZC12"),
    ];
}

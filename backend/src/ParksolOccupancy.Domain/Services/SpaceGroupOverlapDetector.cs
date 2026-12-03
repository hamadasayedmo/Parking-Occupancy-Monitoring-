using ParksolOccupancy.Domain.Entities;

namespace ParksolOccupancy.Domain.Services;

/// <summary>
/// Identity of one physical sensor-detector: the concentrator it belongs to plus its SensorDetector.id.
/// The Parksol documentation does not guarantee that SensorDetector.id is unique across concentrators,
/// so the ID alone is never used to decide that two entries are the same sensor.
/// A null concentrator means Parksol did not report concetratorId for that entry.
/// </summary>
public readonly record struct SensorKey(int? ConcentratorId, int SensorDetectorId)
{
    public override string ToString() =>
        ConcentratorId.HasValue ? $"{ConcentratorId}:{SensorDetectorId}" : $"?:{SensorDetectorId}";
}

public sealed record SensorOverlapConflict(
    int FirstParksolSpaceGroupId,
    string? FirstDescription,
    int SecondParksolSpaceGroupId,
    string? SecondDescription,
    IReadOnlyList<int> OverlappingSensorDetectorIds,
    IReadOnlyList<SensorKey> OverlappingSensors);

/// <summary>
/// Prevents double-counting parking spaces across mapped Parksol SpaceGroups by checking both:
/// 1. Duplicate ParksolSpaceGroupIds in an aggregation set.
/// 2. Shared physical sensors (same concentrator AND same SensorDetector.id) across different SpaceGroups
///    (for example, a building-wide display group vs. a floor sensor group).
/// </summary>
public static class SpaceGroupOverlapDetector
{
    public static SensorKey KeyOf(ParksolSpaceGroupSensor sensor) =>
        new(sensor.ConcentratorId, sensor.ParksolSensorDetectorId);

    public static IReadOnlyList<SensorOverlapConflict> FindSensorOverlaps(
        IEnumerable<ParksolSpaceGroup> spaceGroups)
    {
        var groups = spaceGroups.ToList();
        var conflicts = new List<SensorOverlapConflict>();

        for (var i = 0; i < groups.Count; i++)
        {
            var first = groups[i];
            if (first.Sensors.Count == 0)
            {
                continue;
            }

            var firstKeys = first.Sensors.Select(KeyOf).ToHashSet();

            for (var j = i + 1; j < groups.Count; j++)
            {
                var second = groups[j];
                if (second.Sensors.Count == 0 || first.ParksolSpaceGroupId == second.ParksolSpaceGroupId)
                {
                    continue;
                }

                var shared = second.Sensors
                    .Select(KeyOf)
                    .Where(firstKeys.Contains)
                    .Distinct()
                    .OrderBy(k => k.ConcentratorId ?? -1)
                    .ThenBy(k => k.SensorDetectorId)
                    .ToList();

                if (shared.Count > 0)
                {
                    conflicts.Add(new SensorOverlapConflict(
                        FirstParksolSpaceGroupId: first.ParksolSpaceGroupId,
                        FirstDescription: first.Description,
                        SecondParksolSpaceGroupId: second.ParksolSpaceGroupId,
                        SecondDescription: second.Description,
                        OverlappingSensorDetectorIds: shared.Select(k => k.SensorDetectorId).Distinct().OrderBy(id => id).ToList(),
                        OverlappingSensors: shared));
                }
            }
        }

        return conflicts;
    }

    public static IReadOnlyList<ParksolSpaceGroup> DeduplicateBySpaceGroupId(
        IEnumerable<ParksolSpaceGroup> spaceGroups)
    {
        return spaceGroups
            .GroupBy(g => g.ParksolSpaceGroupId)
            .Select(g => g.First())
            .ToList();
    }
}

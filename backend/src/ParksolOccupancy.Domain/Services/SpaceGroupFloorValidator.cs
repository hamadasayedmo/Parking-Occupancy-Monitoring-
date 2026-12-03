using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Domain.Services;

public sealed record SpaceGroupValidationResult(
    SpaceGroupValidationStatus Status,
    IReadOnlyList<int> ConcentratorIds,
    IReadOnlyList<string> Reasons)
{
    public bool AllowsCounting(SpaceGroupValidationMode mode) =>
        mode == SpaceGroupValidationMode.Legacy ||
        Status is SpaceGroupValidationStatus.Valid or SpaceGroupValidationStatus.NotApplicable;
}

/// <summary>
/// Floor assignment of a concentrator as known to the validator.
/// </summary>
public sealed record ConcentratorFloorAssignment(Guid FloorId, MappingConfirmationStatus Status);

/// <summary>
/// Checks a SpaceGroup's sensor membership against the ZC-to-floor table. A SpaceGroup is a Parksol
/// grouping (often built for displays) and is not automatically a floor; this check is what makes a
/// group trustworthy as a floor's source of numbers.
/// </summary>
public static class SpaceGroupFloorValidator
{
    public static SpaceGroupValidationResult Validate(
        ParksolSpaceGroup group,
        Guid? mappedFloorId,
        IReadOnlyDictionary<int, ConcentratorFloorAssignment> concentratorAssignments)
    {
        if (mappedFloorId is null)
        {
            return new SpaceGroupValidationResult(SpaceGroupValidationStatus.NotMapped, [], []);
        }

        if (group.SpaceGroupType != ParksolSpaceGroupType.Sensors)
        {
            return new SpaceGroupValidationResult(
                SpaceGroupValidationStatus.NotApplicable,
                [],
                ["Not a SENSORS group; sensor-to-controller membership does not apply."]);
        }

        if (group.Sensors.Count == 0)
        {
            return new SpaceGroupValidationResult(
                SpaceGroupValidationStatus.MissingSensorMembership,
                [],
                ["Parksol returned no sensor list for this group, so its floor cannot be verified."]);
        }

        var missingConcentrator = group.Sensors.Count(s => s.ConcentratorId is null);
        var concentratorIds = group.Sensors
            .Where(s => s.ConcentratorId.HasValue)
            .Select(s => s.ConcentratorId!.Value)
            .Distinct()
            .OrderBy(id => id)
            .ToList();

        if (missingConcentrator > 0)
        {
            return new SpaceGroupValidationResult(
                SpaceGroupValidationStatus.MissingSensorMembership,
                concentratorIds,
                [$"{missingConcentrator} sensor(s) have no concetratorId, so their controller is unknown."]);
        }

        var reasons = new List<string>();
        var unconfirmed = new List<int>();
        var otherFloors = new List<int>();

        foreach (var concentratorId in concentratorIds)
        {
            if (!concentratorAssignments.TryGetValue(concentratorId, out var assignment) ||
                assignment.Status != MappingConfirmationStatus.Confirmed)
            {
                unconfirmed.Add(concentratorId);
            }
            else if (assignment.FloorId != mappedFloorId.Value)
            {
                otherFloors.Add(concentratorId);
            }
        }

        if (otherFloors.Count > 0)
        {
            reasons.Add($"Controller(s) {string.Join(", ", otherFloors)} are confirmed for a different floor.");
            if (unconfirmed.Count > 0)
            {
                reasons.Add($"Controller(s) {string.Join(", ", unconfirmed)} have no confirmed floor.");
            }

            return new SpaceGroupValidationResult(SpaceGroupValidationStatus.CrossFloor, concentratorIds, reasons);
        }

        if (unconfirmed.Count > 0)
        {
            reasons.Add($"Controller(s) {string.Join(", ", unconfirmed)} have no confirmed floor.");
            return new SpaceGroupValidationResult(SpaceGroupValidationStatus.ConcentratorNotConfirmed, concentratorIds, reasons);
        }

        return new SpaceGroupValidationResult(SpaceGroupValidationStatus.Valid, concentratorIds, []);
    }
}

public static class ControllerHealthEvaluator
{
    /// <summary>
    /// Derives controller availability from documented fields only. <paramref name="staleAfter"/> is how old
    /// a successful status reading may be before it is no longer trusted.
    /// </summary>
    public static ControllerHealth Evaluate(ParksolConcentrator concentrator, DateTimeOffset now, TimeSpan staleAfter)
    {
        if (!concentrator.ReportedInLatestInventory)
        {
            return ControllerHealth.Unknown;
        }

        if (!concentrator.Active)
        {
            return ControllerHealth.Inactive;
        }

        // A failed or stale status read means the previous values can no longer be trusted.
        if (concentrator.StatusReadAtUtc is null ||
            concentrator.StatusError is not null ||
            concentrator.StatusActive is null ||
            now - concentrator.StatusReadAtUtc.Value > staleAfter)
        {
            return ControllerHealth.Unknown;
        }

        if (concentrator.StatusActive == false)
        {
            return ControllerHealth.Inactive;
        }

        return concentrator.StatusServiceMode == true
            ? ControllerHealth.ServiceMode
            : ControllerHealth.Available;
    }
}

namespace ParksolOccupancy.Domain.Enums;

/// <summary>
/// How SpaceGroup floor mappings are checked against the confirmed ZC-to-floor table before being counted.
/// </summary>
public enum SpaceGroupValidationMode
{
    /// <summary>
    /// A confirmed SENSORS group is counted only when every sensor in it belongs to a concentrator
    /// that is confirmed for the same floor. Groups that cross floors or cannot be checked are excluded.
    /// </summary>
    RequireConcentratorValidation = 0,

    /// <summary>Previous behaviour: every confirmed mapping is counted without membership checks.</summary>
    Legacy = 1
}

public enum SpaceGroupValidationStatus
{
    /// <summary>Every sensor belongs to a concentrator confirmed for the group's floor.</summary>
    Valid = 0,

    /// <summary>Sensors belong to concentrators confirmed for a different floor (or several floors).</summary>
    CrossFloor = 1,

    /// <summary>At least one sensor belongs to a concentrator with no confirmed floor mapping.</summary>
    ConcentratorNotConfirmed = 2,

    /// <summary>The group's sensor membership (or the concetratorId of its sensors) is unknown, so it cannot be checked.</summary>
    MissingSensorMembership = 3,

    /// <summary>Not a SENSORS group (COUNTERS, CIRCULATION, CAMERAS); sensor membership does not apply.</summary>
    NotApplicable = 4,

    /// <summary>The SpaceGroup has no floor mapping, so there is nothing to validate.</summary>
    NotMapped = 5
}

/// <summary>
/// Availability of a concentrator derived only from documented fields (Concentrator.active,
/// ConcentratorStatus.active, ConcentratorStatus.serviceMode) and from whether our reads succeed.
/// It says nothing about individual sensors; sensors on a non-Available controller are reported as
/// "offline or unknown" without asserting what Parksol itself considers them.
/// </summary>
public enum ControllerHealth
{
    Available = 0,
    Inactive = 1,
    ServiceMode = 2,

    /// <summary>Status not read yet, last read failed, reading is stale, or the concentrator vanished from the list.</summary>
    Unknown = 3
}

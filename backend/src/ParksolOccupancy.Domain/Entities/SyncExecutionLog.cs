using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// Audit log of periodic or manual synchronization runs against Parksol.
/// </summary>
public sealed class SyncExecutionLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public string TriggerSource { get; set; } = "Scheduled";
    public ParksolDataSourceMode DataSourceMode { get; set; } = ParksolDataSourceMode.Mock;
    public bool Succeeded { get; set; }
    public int SpaceGroupsProcessed { get; set; }
    public int? HttpStatusCode { get; set; }
    public string? ErrorMessage { get; set; }

    /// <summary>Category of the failure (for example LicenseDisabled, Network, Tls); null when the run succeeded cleanly.</summary>
    public string? ErrorCategory { get; set; }

    public int ConcentratorsProcessed { get; set; }
}

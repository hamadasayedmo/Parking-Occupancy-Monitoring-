using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Domain.Entities;

/// <summary>
/// Configurable administrator-managed mapping between one <see cref="ParksolSpaceGroup"/>
/// and one internal <see cref="ParkingFloor"/>.
/// A 1-to-1 unique constraint on <see cref="ParksolSpaceGroupEntityId"/> prevents mapping
/// the same SpaceGroup to multiple floors/projects.
/// </summary>
public sealed class SpaceGroupFloorMapping
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ParksolSpaceGroupEntityId { get; set; }
    public ParksolSpaceGroup? ParksolSpaceGroup { get; set; }

    public Guid ParkingFloorId { get; set; }
    public ParkingFloor? ParkingFloor { get; set; }

    public MappingConfirmationStatus Status { get; set; } = MappingConfirmationStatus.PendingConfirmation;
    public string? Notes { get; set; }

    public string ConfiguredBy { get; set; } = "system";
    public DateTimeOffset ConfiguredAtUtc { get; set; } = DateTimeOffset.UtcNow;

    public string? ConfirmedBy { get; set; }
    public DateTimeOffset? ConfirmedAtUtc { get; set; }

    public bool IsConfirmedForAggregation => Status == MappingConfirmationStatus.Confirmed;
}

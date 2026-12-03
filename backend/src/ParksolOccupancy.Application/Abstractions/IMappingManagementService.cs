using ParksolOccupancy.Application.Contracts;

namespace ParksolOccupancy.Application.Abstractions;

public interface IMappingManagementService
{
    Task<IReadOnlyList<ProjectWithFloorsDto>> GetProjectsAsync(CancellationToken cancellationToken = default);

    Task<ProjectWithFloorsDto> CreateProjectAsync(
        SaveProjectRequest request,
        CancellationToken cancellationToken = default);

    Task<ProjectWithFloorsDto> UpdateProjectAsync(
        Guid projectId,
        SaveProjectRequest request,
        CancellationToken cancellationToken = default);

    Task<FloorItemDto> CreateFloorAsync(
        Guid projectId,
        SaveFloorRequest request,
        CancellationToken cancellationToken = default);

    Task<FloorItemDto> UpdateFloorAsync(
        Guid projectId,
        Guid floorId,
        SaveFloorRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DiscoveredSpaceGroupAdminDto>> GetDiscoveredSpaceGroupsAsync(
        CancellationToken cancellationToken = default);

    Task<SpaceGroupRawTelemetryDto?> GetSpaceGroupRawTelemetryAsync(
        int parksolSpaceGroupId,
        CancellationToken cancellationToken = default);

    Task<DiscoveredSpaceGroupAdminDto> AssignSpaceGroupMappingAsync(
        int parksolSpaceGroupId,
        AssignSpaceGroupMappingRequest request,
        CancellationToken cancellationToken = default);

    Task<DiscoveredSpaceGroupAdminDto> UpdateMappingStatusAsync(
        int parksolSpaceGroupId,
        UpdateMappingStatusRequest request,
        CancellationToken cancellationToken = default);

    Task RemoveMappingAsync(
        int parksolSpaceGroupId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ConcentratorAdminDto>> GetConcentratorsAsync(CancellationToken cancellationToken = default);

    Task<ConcentratorAdminDto> AssignConcentratorMappingAsync(
        int parksolConcentratorId,
        AssignSpaceGroupMappingRequest request,
        CancellationToken cancellationToken = default);

    Task<ConcentratorAdminDto> UpdateConcentratorMappingStatusAsync(
        int parksolConcentratorId,
        UpdateMappingStatusRequest request,
        CancellationToken cancellationToken = default);

    Task RemoveConcentratorMappingAsync(
        int parksolConcentratorId,
        CancellationToken cancellationToken = default);
}

public sealed class DomainConflictException : Exception
{
    public DomainConflictException(string message) : base(message)
    {
    }
}

public sealed class DomainNotFoundException : Exception
{
    public DomainNotFoundException(string message) : base(message)
    {
    }
}

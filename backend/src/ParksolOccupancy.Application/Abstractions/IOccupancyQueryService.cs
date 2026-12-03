using ParksolOccupancy.Application.Contracts;

namespace ParksolOccupancy.Application.Abstractions;

public interface IOccupancyQueryService
{
    Task<OverallDashboardDto> GetOverallDashboardAsync(CancellationToken cancellationToken = default);

    Task<ProjectDetailOccupancyDto?> GetProjectDetailAsync(
        Guid projectId,
        CancellationToken cancellationToken = default);

    Task<SyncStatusSummaryDto> GetSyncStatusSummaryAsync(CancellationToken cancellationToken = default);
}

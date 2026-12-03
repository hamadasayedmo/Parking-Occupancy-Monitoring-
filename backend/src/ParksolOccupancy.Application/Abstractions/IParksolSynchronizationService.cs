using ParksolOccupancy.Application.Contracts;

namespace ParksolOccupancy.Application.Abstractions;

public interface IParksolSynchronizationService
{
    bool IsRunning { get; }

    Task<SyncTriggerResultDto> SynchronizeAsync(
        string triggerSource,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SyncExecutionLogItemDto>> GetRecentSyncLogsAsync(
        int take = 20,
        CancellationToken cancellationToken = default);
}

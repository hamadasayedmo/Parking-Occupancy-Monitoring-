using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;

namespace ParksolOccupancy.Api.BackgroundServices;

/// <summary>
/// Periodically synchronizes parking occupancy data from Parksol using a configurable polling interval.
/// Overlapping executions are prevented by <see cref="IParksolSynchronizationService"/>, and transient
/// failures never terminate the host process.
/// </summary>
public sealed class ParksolSyncBackgroundService : BackgroundService
{
    private readonly IParksolSynchronizationService _syncService;
    private readonly IOptionsMonitor<ParksolOptions> _optionsMonitor;
    private readonly ILogger<ParksolSyncBackgroundService> _logger;

    public ParksolSyncBackgroundService(
        IParksolSynchronizationService syncService,
        IOptionsMonitor<ParksolOptions> optionsMonitor,
        ILogger<ParksolSyncBackgroundService> logger)
    {
        _syncService = syncService;
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Parksol background synchronization worker started.");

        // Perform an initial synchronization pass if enabled.
        if (_optionsMonitor.CurrentValue.EnableBackgroundSync)
        {
            await SafeRunTickAsync(stoppingToken);
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            var opts = _optionsMonitor.CurrentValue;
            var delaySeconds = Math.Clamp(opts.SyncIntervalSeconds, 5, 86400);

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }

            if (_optionsMonitor.CurrentValue.EnableBackgroundSync)
            {
                await SafeRunTickAsync(stoppingToken);
            }
        }

        _logger.LogInformation("Parksol background synchronization worker stopped.");
    }

    private async Task SafeRunTickAsync(CancellationToken stoppingToken)
    {
        try
        {
            await _syncService.SynchronizeAsync("Scheduled", stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal graceful shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception during scheduled Parksol synchronization tick.");
        }
    }
}

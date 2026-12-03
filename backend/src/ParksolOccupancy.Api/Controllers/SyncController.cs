using Microsoft.AspNetCore.Mvc;
using ParksolOccupancy.Api.Security;
using ParksolOccupancy.Application.Abstractions;

namespace ParksolOccupancy.Api.Controllers;

[ApiController]
[Route("api/sync")]
public sealed class SyncController : ControllerBase
{
    private readonly IParksolSynchronizationService _syncService;

    public SyncController(IParksolSynchronizationService syncService)
    {
        _syncService = syncService;
    }

    /// <summary>
    /// Manually triggers an immediate Parksol data synchronization run.
    /// Protected by Admin API Key and guarded against overlapping runs.
    /// </summary>
    [HttpPost("trigger")]
    [RequireAdminApiKey]
    public async Task<IActionResult> TriggerManualSync(CancellationToken cancellationToken)
    {
        var result = await _syncService.SynchronizeAsync("Manual", cancellationToken);
        if (result.WasAlreadyRunning)
        {
            return Conflict(result);
        }

        return Ok(result);
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetSyncHistory([FromQuery] int take = 20, CancellationToken cancellationToken = default)
    {
        var history = await _syncService.GetRecentSyncLogsAsync(take, cancellationToken);
        return Ok(history);
    }
}

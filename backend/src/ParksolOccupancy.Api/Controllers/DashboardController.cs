using Microsoft.AspNetCore.Mvc;
using ParksolOccupancy.Application.Abstractions;

namespace ParksolOccupancy.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public sealed class DashboardController : ControllerBase
{
    private readonly IOccupancyQueryService _occupancyQueryService;

    public DashboardController(IOccupancyQueryService occupancyQueryService)
    {
        _occupancyQueryService = occupancyQueryService;
    }

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview(CancellationToken cancellationToken)
    {
        var overview = await _occupancyQueryService.GetOverallDashboardAsync(cancellationToken);
        return Ok(overview);
    }

    [HttpGet("projects/{projectId:guid}")]
    public async Task<IActionResult> GetProjectDetail(Guid projectId, CancellationToken cancellationToken)
    {
        var detail = await _occupancyQueryService.GetProjectDetailAsync(projectId, cancellationToken);
        if (detail is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Project Not Found",
                Detail = $"Parking project '{projectId}' does not exist."
            });
        }

        return Ok(detail);
    }

    [HttpGet("sync-status")]
    public async Task<IActionResult> GetSyncStatus(CancellationToken cancellationToken)
    {
        var status = await _occupancyQueryService.GetSyncStatusSummaryAsync(cancellationToken);
        return Ok(status);
    }
}

using Microsoft.AspNetCore.Mvc;
using ParksolOccupancy.Api.Security;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Contracts;

namespace ParksolOccupancy.Api.Controllers;

[ApiController]
[Route("api/spacegroups")]
public sealed class SpaceGroupsController : ControllerBase
{
    private readonly IMappingManagementService _mappingService;

    public SpaceGroupsController(IMappingManagementService mappingService)
    {
        _mappingService = mappingService;
    }

    /// <summary>
    /// Lists all discovered Parksol space groups along with current mapping status,
    /// occupancy preview, and physical sensor-overlap warnings.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetDiscoveredSpaceGroups(CancellationToken cancellationToken)
    {
        var groups = await _mappingService.GetDiscoveredSpaceGroupsAsync(cancellationToken);
        return Ok(groups);
    }

    /// <summary>
    /// Returns the preserved verbatim raw Parksol API JSON responses for troubleshooting and verification.
    /// </summary>
    [HttpGet("{parksolSpaceGroupId:int}/raw")]
    [RequireAdminApiKey]
    public async Task<IActionResult> GetRawTelemetry(int parksolSpaceGroupId, CancellationToken cancellationToken)
    {
        var raw = await _mappingService.GetSpaceGroupRawTelemetryAsync(parksolSpaceGroupId, cancellationToken);
        if (raw is null)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "SpaceGroup Not Found",
                Detail = $"Parksol SpaceGroup '{parksolSpaceGroupId}' has not been discovered."
            });
        }

        return Ok(raw);
    }

    /// <summary>
    /// Associates a discovered Parksol SpaceGroup with an internal Project Floor/Area.
    /// Enforces 1-to-1 SpaceGroup mapping and blocks sensor-overlapping confirmations.
    /// </summary>
    [HttpPut("{parksolSpaceGroupId:int}/mapping")]
    [RequireAdminApiKey]
    public async Task<IActionResult> AssignMapping(
        int parksolSpaceGroupId,
        [FromBody] AssignSpaceGroupMappingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _mappingService.AssignSpaceGroupMappingAsync(
            parksolSpaceGroupId,
            request,
            cancellationToken);
        return Ok(result);
    }

    /// <summary>
    /// Updates confirmation status (PendingConfirmation, Confirmed, Excluded) for an existing mapping.
    /// </summary>
    [HttpPatch("{parksolSpaceGroupId:int}/mapping/status")]
    [RequireAdminApiKey]
    public async Task<IActionResult> UpdateMappingStatus(
        int parksolSpaceGroupId,
        [FromBody] UpdateMappingStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _mappingService.UpdateMappingStatusAsync(
            parksolSpaceGroupId,
            request,
            cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{parksolSpaceGroupId:int}/mapping")]
    [RequireAdminApiKey]
    public async Task<IActionResult> RemoveMapping(int parksolSpaceGroupId, CancellationToken cancellationToken)
    {
        await _mappingService.RemoveMappingAsync(parksolSpaceGroupId, cancellationToken);
        return NoContent();
    }
}

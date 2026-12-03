using Microsoft.AspNetCore.Mvc;
using ParksolOccupancy.Api.Security;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Contracts;

namespace ParksolOccupancy.Api.Controllers;

/// <summary>
/// Discovered Parksol concentrators (expected to be the physical ZC controllers) and their floor mappings.
/// Read endpoints are public so the Settings screen can show inventory; writes require the admin key.
/// </summary>
[ApiController]
[Route("api/concentrators")]
public sealed class ConcentratorsController : ControllerBase
{
    private readonly IMappingManagementService _mappingService;

    public ConcentratorsController(IMappingManagementService mappingService)
    {
        _mappingService = mappingService;
    }

    [HttpGet]
    public async Task<IActionResult> GetConcentrators(CancellationToken cancellationToken)
    {
        var concentrators = await _mappingService.GetConcentratorsAsync(cancellationToken);
        return Ok(concentrators);
    }

    [HttpPut("{parksolConcentratorId:int}/mapping")]
    [RequireAdminApiKey]
    public async Task<IActionResult> AssignMapping(
        int parksolConcentratorId,
        [FromBody] AssignSpaceGroupMappingRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _mappingService.AssignConcentratorMappingAsync(
            parksolConcentratorId,
            request,
            cancellationToken);
        return Ok(result);
    }

    [HttpPatch("{parksolConcentratorId:int}/mapping/status")]
    [RequireAdminApiKey]
    public async Task<IActionResult> UpdateMappingStatus(
        int parksolConcentratorId,
        [FromBody] UpdateMappingStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _mappingService.UpdateConcentratorMappingStatusAsync(
            parksolConcentratorId,
            request,
            cancellationToken);
        return Ok(result);
    }

    [HttpDelete("{parksolConcentratorId:int}/mapping")]
    [RequireAdminApiKey]
    public async Task<IActionResult> RemoveMapping(int parksolConcentratorId, CancellationToken cancellationToken)
    {
        await _mappingService.RemoveConcentratorMappingAsync(parksolConcentratorId, cancellationToken);
        return NoContent();
    }
}

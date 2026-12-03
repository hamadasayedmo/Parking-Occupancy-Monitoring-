using Microsoft.AspNetCore.Mvc;
using ParksolOccupancy.Api.Security;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Contracts;

namespace ParksolOccupancy.Api.Controllers;

[ApiController]
[Route("api/projects")]
public sealed class ProjectsController : ControllerBase
{
    private readonly IMappingManagementService _mappingService;

    public ProjectsController(IMappingManagementService mappingService)
    {
        _mappingService = mappingService;
    }

    [HttpGet]
    public async Task<IActionResult> GetProjects(CancellationToken cancellationToken)
    {
        var projects = await _mappingService.GetProjectsAsync(cancellationToken);
        return Ok(projects);
    }

    [HttpPost]
    [RequireAdminApiKey]
    public async Task<IActionResult> CreateProject(
        [FromBody] SaveProjectRequest request,
        CancellationToken cancellationToken)
    {
        var created = await _mappingService.CreateProjectAsync(request, cancellationToken);
        return Created($"/api/dashboard/projects/{created.Id}", created);
    }

    [HttpPut("{projectId:guid}")]
    [RequireAdminApiKey]
    public async Task<IActionResult> UpdateProject(
        Guid projectId,
        [FromBody] SaveProjectRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await _mappingService.UpdateProjectAsync(projectId, request, cancellationToken);
        return Ok(updated);
    }

    [HttpPost("{projectId:guid}/floors")]
    [RequireAdminApiKey]
    public async Task<IActionResult> CreateFloor(
        Guid projectId,
        [FromBody] SaveFloorRequest request,
        CancellationToken cancellationToken)
    {
        var floor = await _mappingService.CreateFloorAsync(projectId, request, cancellationToken);
        return Created($"/api/dashboard/projects/{projectId}", floor);
    }

    [HttpPut("{projectId:guid}/floors/{floorId:guid}")]
    [RequireAdminApiKey]
    public async Task<IActionResult> UpdateFloor(
        Guid projectId,
        Guid floorId,
        [FromBody] SaveFloorRequest request,
        CancellationToken cancellationToken)
    {
        var floor = await _mappingService.UpdateFloorAsync(projectId, floorId, request, cancellationToken);
        return Ok(floor);
    }
}

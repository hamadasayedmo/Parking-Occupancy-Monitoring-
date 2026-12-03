using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Application.Contracts;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Infrastructure.Persistence;

/// <summary>
/// Creates the schema and, in Mock mode only, seeds the ANB building so the dashboard matches
/// the live Parksol floor list. Real mode never invents occupancy.
/// </summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(
        IServiceProvider rootServices,
        CancellationToken cancellationToken = default)
    {
        await using var scope = rootServices.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("ParksolOccupancy.DatabaseInitializer");
        var db = scope.ServiceProvider.GetRequiredService<ParksolOccupancyDbContext>();
        var parksolOptions = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<ParksolOptions>>().CurrentValue;
        var occupancyOptions = scope.ServiceProvider.GetRequiredService<IOptionsMonitor<OccupancyOptions>>().CurrentValue;

        await db.Database.EnsureCreatedAsync(cancellationToken);
        await SchemaCompatibility.ApplyAsync(db, logger, cancellationToken);

        if (parksolOptions.Mode != ParksolDataSourceMode.Mock || !occupancyOptions.SeedDemoProjectsInMockMode)
        {
            return;
        }

        var anbReady = await db.ParkingProjects.AnyAsync(p => p.Code == AnbSiteCatalog.ProjectCode, cancellationToken)
            && !await db.ParkingProjects.AnyAsync(p => p.Code != AnbSiteCatalog.ProjectCode, cancellationToken)
            && await db.ParkingFloors.CountAsync(cancellationToken) == AnbSiteCatalog.Floors.Length;

        if (anbReady)
        {
            return;
        }

        logger.LogInformation("MOCK mode — replacing demo projects with the ANB floor layout.");

        db.ConcentratorFloorMappings.RemoveRange(db.ConcentratorFloorMappings);
        db.SpaceGroupFloorMappings.RemoveRange(db.SpaceGroupFloorMappings);
        db.ParkingFloors.RemoveRange(db.ParkingFloors);
        db.ParkingProjects.RemoveRange(db.ParkingProjects);
        await db.SaveChangesAsync(cancellationToken);

        var syncService = scope.ServiceProvider.GetRequiredService<IParksolSynchronizationService>();
        await syncService.SynchronizeAsync("InitialMockBootstrap", cancellationToken);

        var mappingService = scope.ServiceProvider.GetRequiredService<IMappingManagementService>();

        var project = await mappingService.CreateProjectAsync(
            new SaveProjectRequest
            {
                Code = AnbSiteCatalog.ProjectCode,
                Name = AnbSiteCatalog.ProjectName,
                Description = "ANB",
                Location = "ANB",
                IsActive = true
            },
            cancellationToken);

        foreach (var floorDef in AnbSiteCatalog.Floors)
        {
            var floor = await mappingService.CreateFloorAsync(
                project.Id,
                new SaveFloorRequest
                {
                    Code = floorDef.Code,
                    Name = floorDef.Name,
                    DisplayOrder = floorDef.DisplayOrder,
                    IsActive = true
                },
                cancellationToken);

            if (floorDef.ConcentratorId is int concentratorId)
            {
                await mappingService.AssignConcentratorMappingAsync(
                    concentratorId,
                    new AssignSpaceGroupMappingRequest
                    {
                        ParkingFloorId = floor.Id,
                        Status = MappingConfirmationStatus.Confirmed,
                        ActorName = "mock-bootstrap"
                    },
                    cancellationToken);
            }

            if (floorDef.SpaceGroupId is int spaceGroupId)
            {
                await mappingService.AssignSpaceGroupMappingAsync(
                    spaceGroupId,
                    new AssignSpaceGroupMappingRequest
                    {
                        ParkingFloorId = floor.Id,
                        Status = MappingConfirmationStatus.Confirmed,
                        ActorName = "mock-bootstrap"
                    },
                    cancellationToken);
            }
        }
    }
}

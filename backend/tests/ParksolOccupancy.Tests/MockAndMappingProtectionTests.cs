using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Services;
using ParksolOccupancy.Infrastructure.Parksol;
using ParksolOccupancy.Infrastructure.Persistence;

namespace ParksolOccupancy.Tests;

public sealed class MockAndMappingProtectionTests
{
    [Fact]
    public async Task MockParksolApiClient_ProvidesRealisticV683Data_AndDetectsDisplaySummaryGroupSensorOverlap()
    {
        var mockClient = new MockParksolApiClient(NullLogger<MockParksolApiClient>.Instance);
        Assert.Equal(ParksolDataSourceMode.Mock, mockClient.Mode);

        var testResult = await mockClient.TestConnectionAsync();
        Assert.Equal("ok", testResult.Data.Status);

        var spaceGroups = await mockClient.GetSpaceGroupsAsync();
        Assert.Equal(16, spaceGroups.Data.Count);

        var domainGroups = new List<ParksolSpaceGroup>();
        foreach (var dto in spaceGroups.Data)
        {
            var sensors = await mockClient.GetSpaceGroupSensorDetectorsAsync(dto.Id);
            domainGroups.Add(new ParksolSpaceGroup
            {
                ParksolSpaceGroupId = dto.Id,
                Description = dto.Description,
                SpaceGroupType = dto.ToDomainSpaceGroupType(),
                Active = dto.Active,
                Sensors = sensors.Data
                    .Select(s => new ParksolSpaceGroupSensor { ParksolSensorDetectorId = s.Id })
                    .ToList()
            });
        }

        // Verify SpaceGroupOverlapDetector catches overlapping sensors between floor groups (101, 102)
        // and the VMS display summary group (109) so spaces are never double-counted.
        var overlaps = SpaceGroupOverlapDetector.FindSensorOverlaps(domainGroups);
        Assert.Equal(2, overlaps.Count);
        Assert.Contains(overlaps, c =>
            c.FirstParksolSpaceGroupId == 101 &&
            c.SecondParksolSpaceGroupId == 109 &&
            c.OverlappingSensorDetectorIds.Contains(1001));
        Assert.Contains(overlaps, c =>
            c.FirstParksolSpaceGroupId == 102 &&
            c.SecondParksolSpaceGroupId == 109 &&
            c.OverlappingSensorDetectorIds.Contains(2001));
    }

    [Fact]
    public async Task DbContext_EnforcesUniqueOneToOneSpaceGroupMappingConstraint_PreventingDoubleCounting()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var options = new DbContextOptionsBuilder<ParksolOccupancyDbContext>()
            .UseSqlite(connection)
            .Options;

        await using var db = new ParksolOccupancyDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var project = new ParkingProject { Code = "PRJ-01", Name = "Central Plaza" };
        var floorB1 = new ParkingFloor { ParkingProject = project, Code = "B1", Name = "Basement 1" };
        var floorB2 = new ParkingFloor { ParkingProject = project, Code = "B2", Name = "Basement 2" };
        var spaceGroup = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 101,
            Description = "Tower A - B1",
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Active = true,
            ReportedTotalSpaces = 50
        };

        db.ParkingProjects.Add(project);
        db.ParkingFloors.AddRange(floorB1, floorB2);
        db.ParksolSpaceGroups.Add(spaceGroup);
        await db.SaveChangesAsync();

        db.SpaceGroupFloorMappings.Add(new SpaceGroupFloorMapping
        {
            ParksolSpaceGroupEntityId = spaceGroup.Id,
            ParkingFloorId = floorB1.Id,
            Status = MappingConfirmationStatus.Confirmed,
            ConfiguredBy = "admin"
        });
        await db.SaveChangesAsync();

        // Attempting to map the same ParksolSpaceGroup to a second floor must fail at the database constraint level.
        await using var secondDb = new ParksolOccupancyDbContext(options);
        secondDb.SpaceGroupFloorMappings.Add(new SpaceGroupFloorMapping
        {
            ParksolSpaceGroupEntityId = spaceGroup.Id,
            ParkingFloorId = floorB2.Id,
            Status = MappingConfirmationStatus.Confirmed,
            ConfiguredBy = "admin"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => secondDb.SaveChangesAsync());
    }
}

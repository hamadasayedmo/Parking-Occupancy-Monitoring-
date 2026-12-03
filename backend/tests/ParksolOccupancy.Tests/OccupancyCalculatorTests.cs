using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Models;
using ParksolOccupancy.Domain.Services;

namespace ParksolOccupancy.Tests;

public sealed class OccupancyCalculatorTests
{
    [Fact]
    public void CalculateForSpaceGroup_SensorsGroup_ExcludesFailedReservedClosedSleepingAndBuffersFromTotals()
    {
        var group = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 101,
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Active = true,
            ReportedTotalSpaces = 50
        };

        var snapshot = new SpaceGroupOccupancySnapshot
        {
            GroupActive = true,
            Configured = true,
            ForDeletion = false,
            GroupTotalSpaces = 50,
            GroupFreeSpaces = 12,
            TotalBufferSpaces = 2,
            FreeBufferSpaces = 1,
            HasSensorDetectorsStatus = true,
            TotalCount = 50,
            TotalSensorCount = 50,
            OccupiedCount = 34,
            FreeCount = 12,
            FailedCount = 1,
            PotentiallyFailedCount = 0,
            ReservedCount = 2,
            ClosedCount = 1,
            SleepingCount = 0,
            EnabledCount = 50,
            ActiveCount = 49
        };

        var result = OccupancyCalculator.CalculateForSpaceGroup(group, snapshot);

        Assert.True(result.IsOperational);
        Assert.Equal(OccupancyCalculationSource.SensorDetectorsStatus, result.CalculationSource);

        // Operational totals strictly equal occupiedCount + freeCount (34 + 12 = 46), NOT 50!
        Assert.Equal(34, result.OccupiedSpaces);
        Assert.Equal(12, result.AvailableSpaces);
        Assert.Equal(46, result.TotalSpaces);
        Assert.Equal(73.91m, result.OccupancyPercentage);

        // Non-standard categories are preserved transparently and never silently folded into free/occupied.
        Assert.Equal(1, result.SpecialSpaces.FailedCount);
        Assert.Equal(2, result.SpecialSpaces.ReservedCount);
        Assert.Equal(1, result.SpecialSpaces.ClosedCount);
        Assert.Equal(0, result.SpecialSpaces.SleepingCount);
        Assert.Equal(1, result.SpecialSpaces.InactiveDetectorCount);
        Assert.Equal(2, result.SpecialSpaces.TotalBufferSpaces);
        Assert.Equal(1, result.SpecialSpaces.FreeBufferSpaces);
        Assert.Equal(50, result.SpecialSpaces.ReportedGroupTotalSpaces);
    }

    [Fact]
    public void CalculateForSpaceGroup_WhenMarkedForDeletionOrInactive_ReturnsNonOperationalZeroMetrics()
    {
        var group = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 301,
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Active = false,
            ReportedTotalSpaces = 15
        };

        var snapshot = new SpaceGroupOccupancySnapshot
        {
            GroupActive = false,
            Configured = false,
            ForDeletion = true,
            GroupTotalSpaces = 15,
            HasSensorDetectorsStatus = true,
            TotalCount = 15,
            OccupiedCount = 5,
            FreeCount = 10
        };

        var result = OccupancyCalculator.CalculateForSpaceGroup(group, snapshot);

        Assert.False(result.IsOperational);
        Assert.Equal(0, result.OccupiedSpaces);
        Assert.Equal(0, result.AvailableSpaces);
        Assert.Equal(0, result.TotalSpaces);
        Assert.Equal(0m, result.OccupancyPercentage);
    }

    [Fact]
    public void CalculateForSpaceGroup_CirculationGroup_UsesLoopCountsWithoutIncludingBuffers()
    {
        var group = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 202,
            SpaceGroupType = ParksolSpaceGroupType.Circulation,
            Active = true,
            ReportedTotalSpaces = 60
        };

        var snapshot = new SpaceGroupOccupancySnapshot
        {
            GroupActive = true,
            Configured = true,
            ForDeletion = false,
            GroupTotalSpaces = 60,
            GroupFreeSpaces = 18,
            TotalBufferSpaces = 4,
            FreeBufferSpaces = 2,
            LoopTotalSpaces = 60,
            LoopFreeSpaces = 18,
            ParkingCount = 42,
            HasSensorDetectorsStatus = false
        };

        var result = OccupancyCalculator.CalculateForSpaceGroup(group, snapshot);

        Assert.True(result.IsOperational);
        Assert.Equal(OccupancyCalculationSource.SpaceGroupStatusCirculation, result.CalculationSource);
        Assert.Equal(42, result.OccupiedSpaces);
        Assert.Equal(18, result.AvailableSpaces);
        Assert.Equal(60, result.TotalSpaces);
        Assert.Equal(70.00m, result.OccupancyPercentage);
        Assert.Equal(4, result.SpecialSpaces.TotalBufferSpaces);
    }

    [Fact]
    public void CalculateForSpaceGroup_DefaultPolicy_IsOccupiedCountAndFreeCount_WithAllOtherCategoriesSeparate()
    {
        var group = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 500,
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Active = true
        };

        var snapshot = new SpaceGroupOccupancySnapshot
        {
            GroupActive = true,
            Configured = true,
            HasSensorDetectorsStatus = true,
            TotalCount = 100,
            OccupiedCount = 40,
            FreeCount = 30,
            ReservedCount = 10,
            FailedCount = 8,
            ClosedCount = 6,
            SleepingCount = 4,
            TotalBufferSpaces = 2,
            FreeBufferSpaces = 1
        };

        // No policy argument: the default must apply.
        var result = OccupancyCalculator.CalculateForSpaceGroup(group, snapshot);

        Assert.Equal(40, result.OccupiedSpaces);   // occupiedCount only
        Assert.Equal(30, result.AvailableSpaces);  // freeCount only
        Assert.Equal(70, result.TotalSpaces);      // occupied + available
        Assert.Equal(10, result.SpecialSpaces.ReservedCount);
        Assert.Equal(8, result.SpecialSpaces.FailedCount);
        Assert.Equal(6, result.SpecialSpaces.ClosedCount);
        Assert.Equal(4, result.SpecialSpaces.SleepingCount);
        Assert.Equal(2, result.SpecialSpaces.TotalBufferSpaces);
        Assert.Equal(ReservedSpacePolicy.ExcludeAndReportSeparately, new Application.Configuration.OccupancyOptions().ReservedSpacePolicy);
    }

    [Fact]
    public void CalculateForSpaceGroup_WhenReservedPolicyCountAsOccupied_IncludesReservedInOccupiedAndTotal()
    {
        var group = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 101,
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Active = true,
            ReportedTotalSpaces = 50
        };

        var snapshot = new SpaceGroupOccupancySnapshot
        {
            GroupActive = true,
            Configured = true,
            ForDeletion = false,
            GroupTotalSpaces = 50,
            GroupFreeSpaces = 12,
            HasSensorDetectorsStatus = true,
            TotalCount = 50,
            OccupiedCount = 34,
            FreeCount = 12,
            ReservedCount = 2,
            FailedCount = 1,
            ClosedCount = 1
        };

        var result = OccupancyCalculator.CalculateForSpaceGroup(
            group,
            snapshot,
            ReservedSpacePolicy.CountAsOccupiedCapacity);

        Assert.True(result.IsOperational);
        Assert.Equal(36, result.OccupiedSpaces); // 34 + 2 reserved
        Assert.Equal(12, result.AvailableSpaces);
        Assert.Equal(48, result.TotalSpaces);    // failed(1) and closed(1) still strictly excluded!
        Assert.Equal(75.00m, result.OccupancyPercentage);
        Assert.Equal(2, result.SpecialSpaces.ReservedCount);
    }

    [Fact]
    public void CalculatePercentage_WhenTotalSpacesIsZero_ReturnsZero()
    {
        Assert.Equal(0m, OccupancyCalculator.CalculatePercentage(0, 0));
    }
}

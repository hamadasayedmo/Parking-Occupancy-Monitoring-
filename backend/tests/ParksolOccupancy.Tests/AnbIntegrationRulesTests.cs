using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using ParksolOccupancy.Domain.Entities;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Domain.Services;
using ParksolOccupancy.Infrastructure.Parksol;

namespace ParksolOccupancy.Tests;

/// <summary>
/// Rules required for the ANB site: composite sensor identity, ZC-to-floor validation,
/// controller health / offline reporting, and TLS certificate pinning.
/// </summary>
public sealed class AnbIntegrationRulesTests
{
    [Fact]
    public void SensorKey_SameDetectorId_OnDifferentConcentrators_AreDistinct()
    {
        var a = new SensorKey(10, 1001);
        var b = new SensorKey(12, 1001);

        Assert.NotEqual(a, b);
        Assert.Equal("10:1001", a.ToString());
        Assert.Equal("12:1001", b.ToString());
    }

    [Fact]
    public void FindSensorOverlaps_DoesNotTreatSameDetectorId_OnDifferentConcentrators_AsOverlap()
    {
        var first = MakeGroup(101, (10, 1001), (10, 1002));
        var second = MakeGroup(202, (12, 1001), (12, 1002)); // same detector IDs, different ZCs

        var overlaps = SpaceGroupOverlapDetector.FindSensorOverlaps([first, second]);

        Assert.Empty(overlaps);
    }

    [Fact]
    public void FindSensorOverlaps_DetectsSharedSensor_OnSameConcentrator()
    {
        var first = MakeGroup(101, (10, 1001), (10, 1002));
        var second = MakeGroup(109, (10, 1001), (11, 2001)); // shares 10:1001

        var overlaps = SpaceGroupOverlapDetector.FindSensorOverlaps([first, second]);

        Assert.Single(overlaps);
        Assert.Contains(new SensorKey(10, 1001), overlaps[0].OverlappingSensors);
        Assert.DoesNotContain(new SensorKey(11, 2001), overlaps[0].OverlappingSensors);
    }

    [Fact]
    public void Validate_ConfirmedGroup_WithMatchingConcentrators_IsValid()
    {
        var floorId = Guid.NewGuid();
        var group = MakeGroup(101, (10, 1001), (10, 1002));
        var assignments = new Dictionary<int, ConcentratorFloorAssignment>
        {
            [10] = new(floorId, MappingConfirmationStatus.Confirmed)
        };

        var result = SpaceGroupFloorValidator.Validate(group, floorId, assignments);

        Assert.Equal(SpaceGroupValidationStatus.Valid, result.Status);
        Assert.True(result.AllowsCounting(SpaceGroupValidationMode.RequireConcentratorValidation));
    }

    [Fact]
    public void Validate_CrossFloor_ExcludesGroupFromTotals()
    {
        var floorA = Guid.NewGuid();
        var floorB = Guid.NewGuid();
        var group = MakeGroup(109, (10, 1001), (11, 2001));
        var assignments = new Dictionary<int, ConcentratorFloorAssignment>
        {
            [10] = new(floorA, MappingConfirmationStatus.Confirmed),
            [11] = new(floorB, MappingConfirmationStatus.Confirmed)
        };

        var result = SpaceGroupFloorValidator.Validate(group, floorA, assignments);

        Assert.Equal(SpaceGroupValidationStatus.CrossFloor, result.Status);
        Assert.False(result.AllowsCounting(SpaceGroupValidationMode.RequireConcentratorValidation));
        Assert.True(result.AllowsCounting(SpaceGroupValidationMode.Legacy));
    }

    [Fact]
    public void Validate_UnconfirmedConcentrator_ExcludesGroup()
    {
        var floorId = Guid.NewGuid();
        var group = MakeGroup(101, (10, 1001));
        var assignments = new Dictionary<int, ConcentratorFloorAssignment>
        {
            [10] = new(floorId, MappingConfirmationStatus.PendingConfirmation)
        };

        var result = SpaceGroupFloorValidator.Validate(group, floorId, assignments);

        Assert.Equal(SpaceGroupValidationStatus.ConcentratorNotConfirmed, result.Status);
        Assert.False(result.AllowsCounting(SpaceGroupValidationMode.RequireConcentratorValidation));
    }

    [Fact]
    public void Validate_MissingConcentratorId_IsMissingMembership()
    {
        var floorId = Guid.NewGuid();
        var group = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 101,
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Sensors =
            [
                new ParksolSpaceGroupSensor { ParksolSensorDetectorId = 1, ConcentratorId = null }
            ]
        };

        var result = SpaceGroupFloorValidator.Validate(group, floorId, new Dictionary<int, ConcentratorFloorAssignment>());

        Assert.Equal(SpaceGroupValidationStatus.MissingSensorMembership, result.Status);
    }

    [Fact]
    public void Validate_UnmappedGroup_IsNotMapped()
    {
        var group = MakeGroup(101, (10, 1001));
        var result = SpaceGroupFloorValidator.Validate(group, mappedFloorId: null, new Dictionary<int, ConcentratorFloorAssignment>());

        Assert.Equal(SpaceGroupValidationStatus.NotMapped, result.Status);
    }

    [Theory]
    [InlineData(true, false, false, ControllerHealth.Available)]
    [InlineData(false, false, false, ControllerHealth.Inactive)]
    [InlineData(true, true, false, ControllerHealth.ServiceMode)]
    [InlineData(true, false, true, ControllerHealth.Unknown)]
    public void ControllerHealth_UsesDocumentedFieldsOnly(
        bool statusActive,
        bool serviceMode,
        bool stale,
        ControllerHealth expected)
    {
        var now = DateTimeOffset.Parse("2026-11-29T12:00:00Z");
        var concentrator = new ParksolConcentrator
        {
            ParksolConcentratorId = 13,
            Active = true,
            ReportedInLatestInventory = true,
            StatusActive = statusActive,
            StatusServiceMode = serviceMode,
            StatusError = null,
            StatusReadAtUtc = stale ? now.AddMinutes(-30) : now.AddSeconds(-10)
        };

        var health = ControllerHealthEvaluator.Evaluate(concentrator, now, TimeSpan.FromMinutes(5));

        Assert.Equal(expected, health);
    }

    [Fact]
    public void ControllerHealth_MissingFromInventory_IsUnknown()
    {
        var concentrator = new ParksolConcentrator
        {
            Active = true,
            ReportedInLatestInventory = false,
            StatusActive = true,
            StatusServiceMode = false,
            StatusReadAtUtc = DateTimeOffset.UtcNow
        };

        Assert.Equal(
            ControllerHealth.Unknown,
            ControllerHealthEvaluator.Evaluate(concentrator, DateTimeOffset.UtcNow, TimeSpan.FromMinutes(5)));
    }

    [Fact]
    public void CertificateValidator_AcceptsNormalChainAndPinnedFingerprint()
    {
        Assert.True(ParksolCertificateValidator.IsTrusted(null, SslPolicyErrors.None, []));

        using var cert = CreateSelfSigned();
        var fingerprint = Convert.ToHexString(cert.GetCertHash(System.Security.Cryptography.HashAlgorithmName.SHA256));

        Assert.False(ParksolCertificateValidator.IsTrusted(cert, SslPolicyErrors.RemoteCertificateNameMismatch, []));
        Assert.True(ParksolCertificateValidator.IsTrusted(
            cert,
            SslPolicyErrors.RemoteCertificateNameMismatch,
            [fingerprint]));
        Assert.False(ParksolCertificateValidator.IsTrusted(
            cert,
            SslPolicyErrors.RemoteCertificateNameMismatch,
            ["0000000000000000000000000000000000000000000000000000000000000000"]));
    }

    [Fact]
    public void OccupancyCalculator_ReservedAndFaultStaySeparate_NeverBecomeAvailable()
    {
        var group = new ParksolSpaceGroup
        {
            ParksolSpaceGroupId = 1,
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Active = true
        };
        var snapshot = new SpaceGroupOccupancySnapshot
        {
            GroupActive = true,
            Configured = true,
            HasSensorDetectorsStatus = true,
            OccupiedCount = 20,
            FreeCount = 10,
            ReservedCount = 3,
            FailedCount = 2,
            PotentiallyFailedCount = 1,
            ClosedCount = 1,
            SleepingCount = 1,
            TotalCount = 38,
            EnabledCount = 35,
            ActiveCount = 34
        };

        var metrics = OccupancyCalculator.CalculateForSpaceGroup(group, snapshot);

        Assert.Equal(20, metrics.OccupiedSpaces);
        Assert.Equal(10, metrics.AvailableSpaces);
        Assert.Equal(30, metrics.TotalSpaces);
        Assert.Equal(3, metrics.SpecialSpaces.ReservedCount);
        Assert.Equal(2, metrics.SpecialSpaces.FailedCount);
        Assert.Equal(1, metrics.SpecialSpaces.PotentiallyFailedCount);
        Assert.Equal(1, metrics.SpecialSpaces.ClosedCount);
        Assert.Equal(1, metrics.SpecialSpaces.SleepingCount);
    }

    private static ParksolSpaceGroup MakeGroup(int id, params (int ConcentratorId, int SensorId)[] sensors) =>
        new()
        {
            ParksolSpaceGroupId = id,
            SpaceGroupType = ParksolSpaceGroupType.Sensors,
            Active = true,
            Sensors = sensors
                .Select(s => new ParksolSpaceGroupSensor
                {
                    ParksolSensorDetectorId = s.SensorId,
                    ConcentratorId = s.ConcentratorId,
                    Address = s.SensorId.ToString()
                })
                .ToList()
        };

    private static X509Certificate2 CreateSelfSigned()
    {
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var request = new CertificateRequest("CN=parksol-test", rsa, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ParksolOccupancy.Application.Contracts;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Infrastructure.Persistence;

namespace ParksolOccupancy.Tests;

public sealed class ApiEndpointIntegrationTests : IAsyncLifetime
{
    private const string TestAdminKey = "integration-test-admin-secret-2026";
    private readonly string _databaseName = $"ParksolOccupancyTest_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program> _factory = null!;
    private HttpClient _client = null!;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public Task InitializeAsync()
    {
        var connStr =
            $"Server=(localdb)\\MSSQLLocalDB;Database={_databaseName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:DefaultConnection", connStr);
                builder.UseSetting("Parksol:Mode", "Mock");
                builder.UseSetting("Parksol:EnableBackgroundSync", "false");
                builder.UseSetting("Occupancy:SeedDemoProjectsInMockMode", "true");
                builder.UseSetting("AdminAuth:ApiKey", TestAdminKey);
            });

        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ParksolOccupancyDbContext>();
            await db.Database.EnsureDeletedAsync();
        }

        await _factory.DisposeAsync();
    }

    [Fact]
    public async Task DashboardAndAdminEndpoints_WorkEndToEndOnSqlServer_WithMockSeedAndOverlapProtection()
    {
        // 1. Dashboard overview returns seeded Mock data with exact operational rollups
        var overviewResp = await _client.GetAsync("/api/dashboard/overview");
        Assert.Equal(HttpStatusCode.OK, overviewResp.StatusCode);

        var overview = await overviewResp.Content.ReadFromJsonAsync<OverallDashboardDto>(JsonOptions);
        Assert.NotNull(overview);
        Assert.True(overview!.IsMockData);
        Assert.Equal(ParksolDataSourceMode.Mock, overview.DataSourceMode);
        var anb = Assert.Single(overview.Projects);
        Assert.Equal("PRJ-ANB", anb.Code);

        // ANB floor-total groups from mock seed: 332 occupied / 208 available / 540 total
        Assert.Equal(332, overview.OverallOccupancy.OccupiedSpaces);
        Assert.Equal(208, overview.OverallOccupancy.AvailableSpaces);
        Assert.Equal(540, overview.OverallOccupancy.TotalSpaces);

        var anbCard = overview.Projects.Single(p => p.Code == "PRJ-ANB");
        var detailResp = await _client.GetAsync($"/api/dashboard/projects/{anbCard.ProjectId}");
        Assert.Equal(HttpStatusCode.OK, detailResp.StatusCode);

        var detail = await detailResp.Content.ReadFromJsonAsync<ProjectDetailOccupancyDto>(JsonOptions);
        Assert.NotNull(detail);
        Assert.Equal(11, detail!.Floors.Count);

        // 3. Manual sync without Admin API Key is rejected with 401
        var unauthSync = await _client.PostAsync("/api/sync/trigger", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthSync.StatusCode);

        // 4. Manual sync with valid X-Admin-Api-Key succeeds
        using var authSyncReq = new HttpRequestMessage(HttpMethod.Post, "/api/sync/trigger");
        authSyncReq.Headers.Add("X-Admin-Api-Key", TestAdminKey);
        var authSyncResp = await _client.SendAsync(authSyncReq);
        Assert.Equal(HttpStatusCode.OK, authSyncResp.StatusCode);

        var targetFloorId = detail.Floors[0].FloorId;
        using var map101 = new HttpRequestMessage(HttpMethod.Put, "/api/spacegroups/101/mapping")
        {
            Content = JsonContent.Create(new AssignSpaceGroupMappingRequest
            {
                ParkingFloorId = targetFloorId,
                Status = MappingConfirmationStatus.Confirmed,
                ActorName = "integration-tester"
            })
        };
        map101.Headers.Add("X-Admin-Api-Key", TestAdminKey);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(map101)).StatusCode);

        using var overlapReq = new HttpRequestMessage(HttpMethod.Put, "/api/spacegroups/109/mapping")
        {
            Content = JsonContent.Create(new AssignSpaceGroupMappingRequest
            {
                ParkingFloorId = targetFloorId,
                Status = MappingConfirmationStatus.Confirmed,
                ActorName = "integration-tester"
            })
        };
        overlapReq.Headers.Add("X-Admin-Api-Key", TestAdminKey);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.SendAsync(overlapReq)).StatusCode);
    }

    [Theory]
    [InlineData("/api/parksol-diagnostics/status")]
    [InlineData("/api/parksol-diagnostics/spacegroups-preview")]
    public async Task ParksolDiagnosticsEndpoints_RequireAdminApiKey_BecauseTheyCallParksolDirectly(string path)
    {
        var anonymous = await _client.GetAsync(path);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var authorizedReq = new HttpRequestMessage(HttpMethod.Get, path);
        authorizedReq.Headers.Add("X-Admin-Api-Key", TestAdminKey);
        var authorized = await _client.SendAsync(authorizedReq);
        Assert.Equal(HttpStatusCode.OK, authorized.StatusCode);
    }
}

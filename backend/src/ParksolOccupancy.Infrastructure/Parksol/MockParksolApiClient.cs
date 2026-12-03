using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Parksol.Models;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Infrastructure.Parksol;

/// <summary>
/// Realistic mock Parksol v6.8.3 API provider backed by schema-accurate JSON fixtures.
/// Clearly tags every payload with <see cref="ParksolDataSourceMode.Mock"/> so mock data
/// is never mistaken for production telemetry.
/// </summary>
public sealed class MockParksolApiClient : IParksolApiClient
{
    private const string ResourceName =
        "ParksolOccupancy.Infrastructure.Parksol.MockData.parksol-mock-v6.8.3.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly Lazy<MockDataset> _dataset;
    private readonly ILogger<MockParksolApiClient> _logger;

    public MockParksolApiClient(ILogger<MockParksolApiClient> logger)
    {
        _logger = logger;
        _dataset = new Lazy<MockDataset>(LoadEmbeddedDataset);
    }

    public ParksolDataSourceMode Mode => ParksolDataSourceMode.Mock;

    public Task<ParksolRawPayload<ParksolApiResponseDto>> TestConnectionAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var data = _dataset.Value.TestResponse;
        var raw = JsonSerializer.Serialize(data, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<ParksolApiResponseDto>(data, raw, ParksolDataSourceMode.Mock));
    }

    public Task<ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>> GetSpaceGroupsAsync(
        string? description = null,
        string? type = null,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        IEnumerable<ParksolSpaceGroupDto> query = _dataset.Value.SpaceGroups;

        if (!string.IsNullOrWhiteSpace(description))
        {
            query = query.Where(g =>
                g.Description is not null &&
                g.Description.Contains(description, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            query = query.Where(g => string.Equals(g.Type, type, StringComparison.OrdinalIgnoreCase));
        }

        if (limit.HasValue && limit.Value > 0)
        {
            query = query.Take(limit.Value);
        }

        var result = query.ToList();
        if (result.Count == 0)
        {
            return Task.FromResult(new ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>(
                Array.Empty<ParksolSpaceGroupDto>(),
                "[]",
                ParksolDataSourceMode.Mock,
                HttpStatusCode.NoContent));
        }

        var raw = JsonSerializer.Serialize(result, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>(
            result,
            raw,
            ParksolDataSourceMode.Mock));
    }

    public Task<ParksolRawPayload<ParksolSpaceGroupDto>> GetSpaceGroupByIdAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var group = _dataset.Value.SpaceGroups.FirstOrDefault(x => x.Id == spaceGroupId);
        if (group is null)
        {
            throw new ParksolApiException(
                $"Mock space group '{spaceGroupId}' was not found.",
                $"spacegroups/{spaceGroupId}",
                HttpStatusCode.NotFound);
        }

        var raw = JsonSerializer.Serialize(group, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<ParksolSpaceGroupDto>(group, raw, ParksolDataSourceMode.Mock));
    }

    public Task<ParksolRawPayload<ParksolSpaceGroupStatusDto>> GetSpaceGroupStatusAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = spaceGroupId.ToString();
        if (!_dataset.Value.SpaceGroupStatuses.TryGetValue(key, out var status))
        {
            throw new ParksolApiException(
                $"Mock status for space group '{spaceGroupId}' was not found.",
                $"spacegroups/{spaceGroupId}/status",
                HttpStatusCode.NotFound);
        }

        var raw = JsonSerializer.Serialize(status, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<ParksolSpaceGroupStatusDto>(status, raw, ParksolDataSourceMode.Mock));
    }

    public Task<ParksolRawPayload<ParksolSpaceGroupSensorDetectorsStatusDto>> GetSpaceGroupSensorDetectorsStatusAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = spaceGroupId.ToString();
        if (!_dataset.Value.SensorDetectorsStatuses.TryGetValue(key, out var status))
        {
            throw new ParksolApiException(
                $"Mock sensor-detectors status for space group '{spaceGroupId}' was not found.",
                $"spacegroups/{spaceGroupId}/sensordetectors/status",
                HttpStatusCode.NotFound);
        }

        var raw = JsonSerializer.Serialize(status, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<ParksolSpaceGroupSensorDetectorsStatusDto>(
            status,
            raw,
            ParksolDataSourceMode.Mock));
    }

    public Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetSpaceGroupSensorDetectorsAsync(
        int spaceGroupId,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var key = spaceGroupId.ToString();
        if (!_dataset.Value.SensorDetectors.TryGetValue(key, out var sensors))
        {
            throw new ParksolApiException(
                $"Mock space group '{spaceGroupId}' was not found.",
                $"spacegroups/{spaceGroupId}/sensordetectors",
                HttpStatusCode.NotFound);
        }

        var list = (limit.HasValue && limit.Value > 0 ? sensors.Take(limit.Value) : sensors).ToList();
        if (list.Count == 0)
        {
            // Mirrors documented Parksol API v6.8.3 204 No Content response when no detectors exist.
            return Task.FromResult(new ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>(
                Array.Empty<ParksolSensorDetectorDto>(),
                "[]",
                ParksolDataSourceMode.Mock,
                HttpStatusCode.NoContent));
        }

        var raw = JsonSerializer.Serialize(list, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>(
            list,
            raw,
            ParksolDataSourceMode.Mock));
    }

    public Task<ParksolRawPayload<IReadOnlyList<ParksolConcentratorDto>>> GetConcentratorsAsync(
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<ParksolConcentratorDto> query = _dataset.Value.Concentrators;
        if (limit.HasValue && limit.Value > 0)
        {
            query = query.Take(limit.Value);
        }

        return Task.FromResult(ToArrayPayload(query.ToList()));
    }

    public Task<ParksolRawPayload<ParksolConcentratorStatusDto>> GetConcentratorStatusAsync(
        int concentratorId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_dataset.Value.ConcentratorStatuses.TryGetValue(concentratorId.ToString(), out var status))
        {
            throw new ParksolApiException(
                $"Mock status for concentrator '{concentratorId}' was not found.",
                $"concentrators/{concentratorId}/status",
                HttpStatusCode.NotFound);
        }

        var raw = JsonSerializer.Serialize(status, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<ParksolConcentratorStatusDto>(status, raw, ParksolDataSourceMode.Mock));
    }

    public Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetConcentratorSensorDetectorsAsync(
        int concentratorId,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_dataset.Value.ConcentratorSensorDetectors.TryGetValue(concentratorId.ToString(), out var sensors))
        {
            throw new ParksolApiException(
                $"Mock concentrator '{concentratorId}' was not found.",
                $"concentrators/{concentratorId}/sensordetectors",
                HttpStatusCode.NotFound);
        }

        var list = (limit.HasValue && limit.Value > 0 ? sensors.Take(limit.Value) : sensors).ToList();
        return Task.FromResult(ToArrayPayload(list));
    }

    public Task<ParksolRawPayload<ParksolSensorDetectorStatusDto>> GetSensorDetectorStatusAsync(
        int concentratorId,
        int sensorDetectorId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var key = $"{concentratorId}:{sensorDetectorId}";
        if (!_dataset.Value.SensorDetectorStatuses.TryGetValue(key, out var status))
        {
            throw new ParksolApiException(
                $"Mock status for sensor '{key}' was not found.",
                $"concentrators/{concentratorId}/sensordetectors/{sensorDetectorId}/status",
                HttpStatusCode.NotFound);
        }

        var raw = JsonSerializer.Serialize(status, SerializerOptions);
        return Task.FromResult(new ParksolRawPayload<ParksolSensorDetectorStatusDto>(status, raw, ParksolDataSourceMode.Mock));
    }

    private static ParksolRawPayload<IReadOnlyList<T>> ToArrayPayload<T>(List<T> items) =>
        items.Count == 0
            // Mirrors the documented 204 No Content response for empty lists.
            ? new ParksolRawPayload<IReadOnlyList<T>>(Array.Empty<T>(), "[]", ParksolDataSourceMode.Mock, HttpStatusCode.NoContent)
            : new ParksolRawPayload<IReadOnlyList<T>>(items, JsonSerializer.Serialize(items, SerializerOptions), ParksolDataSourceMode.Mock);

    private MockDataset LoadEmbeddedDataset()
    {
        _logger.LogInformation("Loading embedded Parksol v6.8.3 mock dataset (MOCK MODE active).");

        var assembly = typeof(MockParksolApiClient).GetTypeInfo().Assembly;
        using var stream = assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Embedded mock dataset resource '{ResourceName}' was not found.");

        return JsonSerializer.Deserialize<MockDataset>(stream)
            ?? throw new InvalidOperationException($"Failed to deserialize embedded mock dataset '{ResourceName}'.");
    }

    private sealed record MockDataset
    {
        [JsonPropertyName("testResponse")]
        public ParksolApiResponseDto TestResponse { get; init; } = new();

        [JsonPropertyName("spaceGroups")]
        public List<ParksolSpaceGroupDto> SpaceGroups { get; init; } = new();

        [JsonPropertyName("spaceGroupStatuses")]
        public Dictionary<string, ParksolSpaceGroupStatusDto> SpaceGroupStatuses { get; init; } = new();

        [JsonPropertyName("sensorDetectorsStatuses")]
        public Dictionary<string, ParksolSpaceGroupSensorDetectorsStatusDto> SensorDetectorsStatuses { get; init; } = new();

        [JsonPropertyName("sensorDetectors")]
        public Dictionary<string, List<ParksolSensorDetectorDto>> SensorDetectors { get; init; } = new();

        [JsonPropertyName("concentrators")]
        public List<ParksolConcentratorDto> Concentrators { get; init; } = new();

        [JsonPropertyName("concentratorStatuses")]
        public Dictionary<string, ParksolConcentratorStatusDto> ConcentratorStatuses { get; init; } = new();

        [JsonPropertyName("concentratorSensorDetectors")]
        public Dictionary<string, List<ParksolSensorDetectorDto>> ConcentratorSensorDetectors { get; init; } = new();

        /// <summary>Keyed "concentratorId:sensorDetectorId".</summary>
        [JsonPropertyName("sensorDetectorStatuses")]
        public Dictionary<string, ParksolSensorDetectorStatusDto> SensorDetectorStatuses { get; init; } = new();
    }
}

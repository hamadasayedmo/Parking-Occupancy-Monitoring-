using ParksolOccupancy.Application.Parksol.Models;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Application.Abstractions;

/// <summary>
/// Dedicated client contract for the documented Parksol External REST API v6.8.3 endpoints.
/// Implemented by both the HTTP Basic Auth client (Real mode) and the Mock response provider (Mock mode).
/// </summary>
public interface IParksolApiClient
{
    ParksolDataSourceMode Mode { get; }

    /// <summary>
    /// Calls GET /tests to verify service reachability and HTTP Basic Authentication validity.
    /// </summary>
    Task<ParksolRawPayload<ParksolApiResponseDto>> TestConnectionAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /spacegroups (handles both 200 OK array and documented 204 No Content).
    /// </summary>
    Task<ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>> GetSpaceGroupsAsync(
        string? description = null,
        string? type = null,
        int? limit = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /spacegroups/{spaceGroupId}.
    /// </summary>
    Task<ParksolRawPayload<ParksolSpaceGroupDto>> GetSpaceGroupByIdAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /spacegroups/{spaceGroupId}/status.
    /// </summary>
    Task<ParksolRawPayload<ParksolSpaceGroupStatusDto>> GetSpaceGroupStatusAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /spacegroups/{spaceGroupId}/sensordetectors/status.
    /// </summary>
    Task<ParksolRawPayload<ParksolSpaceGroupSensorDetectorsStatusDto>> GetSpaceGroupSensorDetectorsStatusAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /spacegroups/{spaceGroupId}/sensordetectors (handles both 200 OK array and documented 204 No Content).
    /// </summary>
    Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetSpaceGroupSensorDetectorsAsync(
        int spaceGroupId,
        int? limit = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /concentrators (handles both 200 OK array and documented 204 No Content).
    /// </summary>
    Task<ParksolRawPayload<IReadOnlyList<ParksolConcentratorDto>>> GetConcentratorsAsync(
        int? limit = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /concentrators/{concentratorId}/status.
    /// </summary>
    Task<ParksolRawPayload<ParksolConcentratorStatusDto>> GetConcentratorStatusAsync(
        int concentratorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /concentrators/{concentratorId}/sensordetectors (handles both 200 OK array and documented 204 No Content).
    /// </summary>
    Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetConcentratorSensorDetectorsAsync(
        int concentratorId,
        int? limit = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Calls GET /concentrators/{concentratorId}/sensordetectors/{sensorDetectorId}/status for ONE sensor.
    /// Used only for on-demand diagnostics; never polled for all sensors.
    /// </summary>
    Task<ParksolRawPayload<ParksolSensorDetectorStatusDto>> GetSensorDetectorStatusAsync(
        int concentratorId,
        int sensorDetectorId,
        CancellationToken cancellationToken = default);
}

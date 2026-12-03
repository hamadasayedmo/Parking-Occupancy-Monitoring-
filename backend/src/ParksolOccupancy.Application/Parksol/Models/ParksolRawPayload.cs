using System.Net;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Application.Parksol.Models;

/// <summary>
/// Wraps a deserialized Parksol API DTO together with its verbatim JSON response and data source mode.
/// </summary>
public sealed record ParksolRawPayload<T>(
    T Data,
    string RawJson,
    ParksolDataSourceMode DataSourceMode,
    HttpStatusCode StatusCode = HttpStatusCode.OK);

/// <summary>
/// Why a Parksol call failed. Operators need to tell a licence problem from a password problem
/// from a network problem, because each one has a different owner and fix.
/// </summary>
public enum ParksolErrorCategory
{
    Unknown = 0,

    /// <summary>The Parksol server answered that its installed licence disables the External REST API.</summary>
    LicenseDisabled,

    /// <summary>HTTP 401 for any other reason (credentials rejected or missing).</summary>
    Unauthorized,

    /// <summary>HTTP 403 (authenticated but the Parksol user lacks permission).</summary>
    Forbidden,

    NotFound,
    Timeout,

    /// <summary>The Parksol server could not be reached (DNS, routing, firewall, connection refused).</summary>
    Network,

    /// <summary>The HTTPS handshake failed, typically because the server certificate is not trusted.</summary>
    Tls,

    RateLimited,
    ServerError,

    /// <summary>The server answered but the payload was empty, malformed, or not what the documented schema describes.</summary>
    InvalidResponse,

    /// <summary>Local configuration is incomplete (missing base URL or credentials).</summary>
    Configuration
}

/// <summary>
/// Represents a safe, credential-redacted error when communicating with Parksol.
/// </summary>
public sealed class ParksolApiException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public string EndpointPath { get; }
    public bool IsTransient { get; }
    public ParksolErrorCategory Category { get; }

    public ParksolApiException(
        string message,
        string endpointPath,
        HttpStatusCode? statusCode = null,
        bool isTransient = false,
        Exception? innerException = null,
        ParksolErrorCategory? category = null)
        : base(message, innerException)
    {
        EndpointPath = endpointPath;
        StatusCode = statusCode;
        IsTransient = isTransient;
        Category = category ?? CategoryFromStatus(statusCode);
    }

    public static ParksolErrorCategory CategoryFromStatus(HttpStatusCode? statusCode) =>
        statusCode switch
        {
            null => ParksolErrorCategory.Unknown,
            HttpStatusCode.Unauthorized => ParksolErrorCategory.Unauthorized,
            HttpStatusCode.Forbidden => ParksolErrorCategory.Forbidden,
            HttpStatusCode.NotFound => ParksolErrorCategory.NotFound,
            HttpStatusCode.RequestTimeout => ParksolErrorCategory.Timeout,
            HttpStatusCode.TooManyRequests => ParksolErrorCategory.RateLimited,
            HttpStatusCode.OK or HttpStatusCode.NoContent => ParksolErrorCategory.InvalidResponse,
            var code when (int)code >= 500 => ParksolErrorCategory.ServerError,
            _ => ParksolErrorCategory.Unknown
        };
}

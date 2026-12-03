using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Application.Parksol.Models;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Infrastructure.Parksol;

/// <summary>
/// Production HTTP client for the Parksol External REST API v6.8.3.
/// Uses HTTP Basic Authentication, enforces timeouts, handles documented 204 No Content responses,
/// preserves raw JSON payloads, and guarantees credentials are never written to logs or exceptions.
/// </summary>
public sealed class HttpParksolApiClient : IParksolApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false
    };

    private readonly HttpClient _httpClient;
    private readonly IOptionsMonitor<ParksolOptions> _optionsMonitor;
    private readonly ILogger<HttpParksolApiClient> _logger;

    public HttpParksolApiClient(
        HttpClient httpClient,
        IOptionsMonitor<ParksolOptions> optionsMonitor,
        ILogger<HttpParksolApiClient> logger)
    {
        _httpClient = httpClient;
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    public ParksolDataSourceMode Mode => ParksolDataSourceMode.Real;

    public Task<ParksolRawPayload<ParksolApiResponseDto>> TestConnectionAsync(
        CancellationToken cancellationToken = default) =>
        SendObjectRequestAsync<ParksolApiResponseDto>("tests", cancellationToken);

    public Task<ParksolRawPayload<IReadOnlyList<ParksolSpaceGroupDto>>> GetSpaceGroupsAsync(
        string? description = null,
        string? type = null,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var queryParts = new List<string>();
        if (!string.IsNullOrWhiteSpace(description))
        {
            queryParts.Add($"description={Uri.EscapeDataString(description)}");
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            queryParts.Add($"type={Uri.EscapeDataString(type)}");
        }

        if (limit.HasValue)
        {
            queryParts.Add($"limit={limit.Value}");
        }

        var path = queryParts.Count > 0
            ? $"spacegroups?{string.Join("&", queryParts)}"
            : "spacegroups";

        return SendArrayRequestAsync<ParksolSpaceGroupDto>(path, cancellationToken);
    }

    public Task<ParksolRawPayload<ParksolSpaceGroupDto>> GetSpaceGroupByIdAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default) =>
        SendObjectRequestAsync<ParksolSpaceGroupDto>($"spacegroups/{spaceGroupId}", cancellationToken);

    public Task<ParksolRawPayload<ParksolSpaceGroupStatusDto>> GetSpaceGroupStatusAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default) =>
        SendObjectRequestAsync<ParksolSpaceGroupStatusDto>($"spacegroups/{spaceGroupId}/status", cancellationToken);

    public Task<ParksolRawPayload<ParksolSpaceGroupSensorDetectorsStatusDto>> GetSpaceGroupSensorDetectorsStatusAsync(
        int spaceGroupId,
        CancellationToken cancellationToken = default) =>
        SendObjectRequestAsync<ParksolSpaceGroupSensorDetectorsStatusDto>(
            $"spacegroups/{spaceGroupId}/sensordetectors/status",
            cancellationToken);

    public Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetSpaceGroupSensorDetectorsAsync(
        int spaceGroupId,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var path = limit.HasValue
            ? $"spacegroups/{spaceGroupId}/sensordetectors?limit={limit.Value}"
            : $"spacegroups/{spaceGroupId}/sensordetectors";

        return SendArrayRequestAsync<ParksolSensorDetectorDto>(path, cancellationToken);
    }

    public Task<ParksolRawPayload<IReadOnlyList<ParksolConcentratorDto>>> GetConcentratorsAsync(
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var path = limit.HasValue ? $"concentrators?limit={limit.Value}" : "concentrators";
        return SendArrayRequestAsync<ParksolConcentratorDto>(path, cancellationToken);
    }

    public Task<ParksolRawPayload<ParksolConcentratorStatusDto>> GetConcentratorStatusAsync(
        int concentratorId,
        CancellationToken cancellationToken = default) =>
        SendObjectRequestAsync<ParksolConcentratorStatusDto>($"concentrators/{concentratorId}/status", cancellationToken);

    public Task<ParksolRawPayload<IReadOnlyList<ParksolSensorDetectorDto>>> GetConcentratorSensorDetectorsAsync(
        int concentratorId,
        int? limit = null,
        CancellationToken cancellationToken = default)
    {
        var path = limit.HasValue
            ? $"concentrators/{concentratorId}/sensordetectors?limit={limit.Value}"
            : $"concentrators/{concentratorId}/sensordetectors";

        return SendArrayRequestAsync<ParksolSensorDetectorDto>(path, cancellationToken);
    }

    public Task<ParksolRawPayload<ParksolSensorDetectorStatusDto>> GetSensorDetectorStatusAsync(
        int concentratorId,
        int sensorDetectorId,
        CancellationToken cancellationToken = default) =>
        SendObjectRequestAsync<ParksolSensorDetectorStatusDto>(
            $"concentrators/{concentratorId}/sensordetectors/{sensorDetectorId}/status",
            cancellationToken);

    private async Task<ParksolRawPayload<T>> SendObjectRequestAsync<T>(
        string relativePath,
        CancellationToken cancellationToken)
    {
        var (statusCode, rawBody) = await ExecuteGetAsync(relativePath, cancellationToken);

        if (statusCode == HttpStatusCode.NoContent || string.IsNullOrWhiteSpace(rawBody))
        {
            throw new ParksolApiException(
                $"Parksol endpoint '{relativePath}' returned empty response ({(int)statusCode}) when a JSON object was expected.",
                relativePath,
                statusCode,
                isTransient: false);
        }

        try
        {
            var dto = JsonSerializer.Deserialize<T>(rawBody, JsonOptions);
            if (dto is null)
            {
                throw new ParksolApiException(
                    $"Parksol endpoint '{relativePath}' returned null JSON payload.",
                    relativePath,
                    statusCode,
                    isTransient: false);
            }

            return new ParksolRawPayload<T>(dto, rawBody, ParksolDataSourceMode.Real, statusCode);
        }
        catch (JsonException ex)
        {
            _logger.LogError(
                ex,
                "Failed to deserialize Parksol JSON response from endpoint {EndpointPath}.",
                relativePath);

            throw new ParksolApiException(
                $"Invalid JSON format received from Parksol endpoint '{relativePath}'.",
                relativePath,
                statusCode,
                isTransient: false,
                innerException: ex);
        }
    }

    private async Task<ParksolRawPayload<IReadOnlyList<T>>> SendArrayRequestAsync<T>(
        string relativePath,
        CancellationToken cancellationToken)
    {
        var (statusCode, rawBody) = await ExecuteGetAsync(relativePath, cancellationToken);

        // Documented in Parksol API v6.8.3: GET /spacegroups and GET /spacegroups/{id}/sensordetectors
        // return HTTP 204 No Content when no records match.
        if (statusCode == HttpStatusCode.NoContent)
        {
            _logger.LogInformation(
                "Parksol endpoint {EndpointPath} returned 204 No Content; treating as empty collection.",
                relativePath);

            return new ParksolRawPayload<IReadOnlyList<T>>(
                Array.Empty<T>(),
                string.IsNullOrWhiteSpace(rawBody) ? "[]" : rawBody,
                ParksolDataSourceMode.Real,
                HttpStatusCode.NoContent);
        }

        if (string.IsNullOrWhiteSpace(rawBody))
        {
            throw new ParksolApiException(
                $"Parksol endpoint '{relativePath}' returned HTTP 200 with an empty body.",
                relativePath,
                statusCode,
                isTransient: false);
        }

        try
        {
            var items = JsonSerializer.Deserialize<List<T>>(rawBody, JsonOptions);
            if (items is null)
            {
                throw new ParksolApiException(
                    $"Parksol endpoint '{relativePath}' returned null JSON array.",
                    relativePath,
                    statusCode,
                    isTransient: false);
            }

            return new ParksolRawPayload<IReadOnlyList<T>>(items, rawBody, ParksolDataSourceMode.Real, statusCode);
        }
        catch (JsonException ex)
        {
            _logger.LogError(
                ex,
                "Failed to deserialize Parksol JSON array from endpoint {EndpointPath}.",
                relativePath);

            throw new ParksolApiException(
                $"Invalid JSON array received from Parksol endpoint '{relativePath}'.",
                relativePath,
                statusCode,
                isTransient: false,
                innerException: ex);
        }
    }

    private async Task<(HttpStatusCode StatusCode, string RawBody)> ExecuteGetAsync(
        string relativePath,
        CancellationToken cancellationToken)
    {
        var options = _optionsMonitor.CurrentValue;
        ValidateRealModeConfiguration(options, relativePath);

        var requestUri = BuildRequestUri(options.BaseUrl!, relativePath);
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Accept.Clear();
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Authorization = BuildBasicAuthHeader(options.Username!, options.Password!);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.RequestTimeoutSeconds, 2, 300)));

        try
        {
            _logger.LogDebug("Sending GET request to Parksol endpoint {EndpointPath}.", relativePath);

            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseContentRead,
                timeoutCts.Token);

            var rawBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);

            if (response.StatusCode is HttpStatusCode.OK or HttpStatusCode.NoContent)
            {
                return (response.StatusCode, rawBody);
            }

            if ((response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) &&
                IsLicenseDisabledResponse(rawBody))
            {
                _logger.LogWarning(
                    "Parksol rejected {EndpointPath} because the External REST API is disabled by the installed Parksol license. " +
                    "Credentials cannot fix this; the vendor must activate the REST API license module.",
                    relativePath);

                throw new ParksolApiException(
                    "The Parksol External REST API is disabled by the installed Parksol license. " +
                    "Vendor license activation is required; changing credentials will not help.",
                    relativePath,
                    response.StatusCode,
                    isTransient: false,
                    category: ParksolErrorCategory.LicenseDisabled);
            }

            var apiErrorSummary = TryExtractParksolApiMessage(rawBody);
            var isTransient = (int)response.StatusCode >= 500 ||
                              response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests;

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _logger.LogWarning(
                    "Parksol authentication/authorization failed on {EndpointPath} with status {StatusCode}. Reason: {ApiMessage}",
                    relativePath,
                    (int)response.StatusCode,
                    apiErrorSummary ?? "Not authorized");
            }
            else
            {
                _logger.LogWarning(
                    "Parksol request to {EndpointPath} failed with status {StatusCode} (Transient={IsTransient}). Reason: {ApiMessage}",
                    relativePath,
                    (int)response.StatusCode,
                    isTransient,
                    apiErrorSummary ?? response.ReasonPhrase ?? "HTTP error");
            }

            throw new ParksolApiException(
                $"Parksol endpoint '{relativePath}' failed with HTTP {(int)response.StatusCode}" +
                (apiErrorSummary is not null ? $": {apiErrorSummary}" : "."),
                relativePath,
                response.StatusCode,
                isTransient);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException ex)
        {
            _logger.LogWarning(
                "Parksol request to {EndpointPath} timed out after {TimeoutSeconds}s.",
                relativePath,
                options.RequestTimeoutSeconds);

            throw new ParksolApiException(
                $"Parksol request to '{relativePath}' timed out after {options.RequestTimeoutSeconds} seconds.",
                relativePath,
                HttpStatusCode.RequestTimeout,
                isTransient: true,
                innerException: ex);
        }
        catch (HttpRequestException ex) when (IsTlsFailure(ex))
        {
            _logger.LogWarning(
                "TLS handshake with Parksol endpoint {EndpointPath} failed: the server certificate is not trusted by this machine.",
                relativePath);

            throw new ParksolApiException(
                $"HTTPS certificate validation failed for Parksol endpoint '{relativePath}'. " +
                "Install the Parksol server certificate (or its CA) in the machine's trusted store, or configure " +
                "Parksol:TrustedServerCertificateSha256 with the exact certificate fingerprint. Validation is never disabled.",
                relativePath,
                statusCode: null,
                isTransient: false,
                innerException: ex,
                category: ParksolErrorCategory.Tls);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(
                "Network error while reaching Parksol endpoint {EndpointPath} ({ErrorType}).",
                relativePath,
                ex.HttpRequestError);

            throw new ParksolApiException(
                $"Unable to reach Parksol server for endpoint '{relativePath}'.",
                relativePath,
                ex.StatusCode,
                isTransient: true,
                innerException: ex,
                category: ParksolErrorCategory.Network);
        }
    }

    /// <summary>
    /// The exact text the Parksol server returns when its licence disables the REST module
    /// (observed on the ANB server and present in the vendor's own UI resources as license.restapi.disabled).
    /// </summary>
    private const string LicenseDisabledMarker = "disabled with this license";

    public static bool IsLicenseDisabledResponse(string? rawBody) =>
        !string.IsNullOrEmpty(rawBody) &&
        rawBody.Length <= 4096 &&
        rawBody.Contains(LicenseDisabledMarker, StringComparison.OrdinalIgnoreCase);

    public static bool IsTlsFailure(HttpRequestException ex)
    {
        if (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            return true;
        }

        for (Exception? inner = ex.InnerException; inner is not null; inner = inner.InnerException)
        {
            if (inner is System.Security.Authentication.AuthenticationException)
            {
                return true;
            }
        }

        return false;
    }

    private static void ValidateRealModeConfiguration(ParksolOptions options, string relativePath)
    {
        if (options.Mode != ParksolDataSourceMode.Real)
        {
            throw new ParksolApiException(
                "Real Parksol HTTP client was invoked while Parksol:Mode is not set to Real.",
                relativePath,
                category: ParksolErrorCategory.Configuration);
        }

        if (string.IsNullOrWhiteSpace(options.BaseUrl) ||
            string.IsNullOrWhiteSpace(options.Username) ||
            string.IsNullOrWhiteSpace(options.Password))
        {
            throw new ParksolApiException(
                "Parksol Real mode requires BaseUrl, Username, and Password to be configured via environment variables or User Secrets.",
                relativePath,
                category: ParksolErrorCategory.Configuration);
        }
    }

    private static Uri BuildRequestUri(string baseUrl, string relativePath)
    {
        var normalizedBase = baseUrl.TrimEnd('/') + "/";
        var normalizedRelative = relativePath.TrimStart('/');
        return new Uri(new Uri(normalizedBase, UriKind.Absolute), normalizedRelative);
    }

    private static AuthenticationHeaderValue BuildBasicAuthHeader(string username, string password)
    {
        // Note: UserInfo carries credentials only into Base64 encoding and is never logged.
        var credentialsBytes = Encoding.UTF8.GetBytes($"{username}:{password}");
        return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(credentialsBytes));
    }

    private static string? TryExtractParksolApiMessage(string? rawBody)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return null;
        }

        try
        {
            var apiResponse = JsonSerializer.Deserialize<ParksolApiResponseDto>(rawBody, JsonOptions);
            if (!string.IsNullOrWhiteSpace(apiResponse?.Message))
            {
                return apiResponse.Message;
            }
        }
        catch (JsonException)
        {
            // Ignore non-APIResponse error payloads; never echo raw HTML/headers that might leak internals.
        }

        return null;
    }
}

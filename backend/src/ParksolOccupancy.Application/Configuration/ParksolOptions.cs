using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Domain.Enums;

namespace ParksolOccupancy.Application.Configuration;

/// <summary>
/// Configuration for Parksol External REST API v6.8.3 integration and polling.
/// Credentials must be supplied via environment variables or User Secrets — never hardcoded or logged.
/// </summary>
public sealed class ParksolOptions
{
    public const string SectionName = "Parksol";

    /// <summary>
    /// Defaults safely to Mock so the system never connects to production unless explicitly configured.
    /// </summary>
    public ParksolDataSourceMode Mode { get; set; } = ParksolDataSourceMode.Mock;

    /// <summary>
    /// Parksol External REST API base URL, e.g. "https://parksol-host/rest/ext".
    /// Required when Mode is Real.
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// HTTP Basic Auth username (configure via User Secrets or PARKSOL__USERNAME environment variable).
    /// </summary>
    [JsonIgnore]
    public string? Username { get; set; }

    /// <summary>
    /// HTTP Basic Auth password (configure via User Secrets or PARKSOL__PASSWORD environment variable).
    /// </summary>
    [JsonIgnore]
    public string? Password { get; set; }

    /// <summary>
    /// Per-request HTTP timeout in seconds.
    /// </summary>
    public int RequestTimeoutSeconds { get; set; } = 15;

    /// <summary>
    /// Periodic synchronization interval in seconds.
    /// </summary>
    public int SyncIntervalSeconds { get; set; } = 60;

    /// <summary>
    /// Enables or pauses the periodic background synchronization worker.
    /// </summary>
    public bool EnableBackgroundSync { get; set; } = true;

    /// <summary>
    /// Optional SHA-256 fingerprints (hex, colons/spaces allowed) of the exact Parksol server certificate(s) to trust
    /// when the certificate is self-signed or issued for a different host name. Certificates that pass normal
    /// validation are always accepted; anything else must match a pin exactly. Validation is never switched off.
    /// </summary>
    public string[] TrustedServerCertificateSha256 { get; set; } = [];

    /// <summary>
    /// Reads documented concentrator data (GET /concentrators, /concentrators/{id}/status and
    /// /concentrators/{id}/sensordetectors) to validate SpaceGroup floor membership and controller health.
    /// </summary>
    public bool ConcentratorSyncEnabled { get; set; } = true;

    /// <summary>
    /// How often the concentrator list and each concentrator's sensor list are re-read. Controller status is read every cycle.
    /// </summary>
    public int ConcentratorInventoryRefreshMinutes { get; set; } = 15;

    /// <summary>
    /// Value sent as the documented "limit" query parameter on list endpoints. The documentation states no default
    /// and no paging, so a generous explicit limit is sent and a warning is recorded if a list comes back exactly full.
    /// </summary>
    public int ListLimit { get; set; } = 1000;

    public static string NormalizeFingerprint(string value) =>
        new string(value.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
}

public sealed class ParksolOptionsValidator : IValidateOptions<ParksolOptions>
{
    public ValidateOptionsResult Validate(string? name, ParksolOptions options)
    {
        var failures = new List<string>();

        if (options.RequestTimeoutSeconds is < 2 or > 300)
        {
            failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.RequestTimeoutSeconds)} must be between 2 and 300 seconds.");
        }

        if (options.SyncIntervalSeconds is < 5 or > 86400)
        {
            failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.SyncIntervalSeconds)} must be between 5 and 86400 seconds.");
        }

        if (options.ConcentratorInventoryRefreshMinutes is < 1 or > 1440)
        {
            failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.ConcentratorInventoryRefreshMinutes)} must be between 1 and 1440 minutes.");
        }

        if (options.ListLimit is < 1 or > 100000)
        {
            failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.ListLimit)} must be between 1 and 100000.");
        }

        foreach (var pin in options.TrustedServerCertificateSha256 ?? [])
        {
            if (ParksolOptions.NormalizeFingerprint(pin).Length != 64)
            {
                failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.TrustedServerCertificateSha256)} entries must be SHA-256 fingerprints (64 hex characters).");
                break;
            }
        }

        if (options.Mode == ParksolDataSourceMode.Real)
        {
            if (string.IsNullOrWhiteSpace(options.BaseUrl))
            {
                failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.BaseUrl)} is required when Mode is Real.");
            }
            else if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri) ||
                     (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.BaseUrl)} must be a valid absolute HTTP/HTTPS URL.");
            }

            if (string.IsNullOrWhiteSpace(options.Username))
            {
                failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.Username)} is required when Mode is Real (set via User Secrets or environment variables).");
            }

            if (string.IsNullOrWhiteSpace(options.Password))
            {
                failures.Add($"{ParksolOptions.SectionName}:{nameof(ParksolOptions.Password)} is required when Mode is Real (set via User Secrets or environment variables).");
            }
        }

        return failures.Count > 0
            ? ValidateOptionsResult.Fail(failures)
            : ValidateOptionsResult.Success;
    }
}

using System.Text.Json.Serialization;

namespace ParksolOccupancy.Application.Configuration;

public sealed class AdminAuthOptions
{
    public const string SectionName = "AdminAuth";

    public string HeaderName { get; set; } = "X-Admin-Api-Key";

    /// <summary>
    /// Secret API key protecting administrative endpoints (mapping management and manual sync trigger).
    /// Must be configured via User Secrets or environment variables in non-development environments.
    /// </summary>
    [JsonIgnore]
    public string? ApiKey { get; set; }
}

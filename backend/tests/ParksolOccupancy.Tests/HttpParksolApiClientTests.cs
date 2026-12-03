using System.Net;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Configuration;
using ParksolOccupancy.Application.Parksol.Models;
using ParksolOccupancy.Domain.Enums;
using ParksolOccupancy.Infrastructure.Parksol;

namespace ParksolOccupancy.Tests;

public sealed class HttpParksolApiClientTests
{
    private const string SecretUsername = "parksol_api_admin_secret";
    private const string SecretPassword = "SuperS3cret!Password#2026";

    [Fact]
    public async Task GetSpaceGroupsAsync_SendsBasicAuthAndAcceptJson_AndNormalizesSlashes()
    {
        HttpRequestMessage? capturedRequest = null;
        var json = """
            [
              {
                "id": 101,
                "description": "Level B1",
                "logicalAddress": "B1",
                "active": true,
                "type": "SENSORS",
                "totalSpaces": 45
              }
            ]
            """;

        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext/",
            handler: req =>
            {
                capturedRequest = req;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            },
            out _);

        var response = await client.GetSpaceGroupsAsync(type: "SENSORS", limit: 10);

        Assert.NotNull(capturedRequest);
        Assert.Equal(
            "https://parksol.internal.local/rest/ext/spacegroups?type=SENSORS&limit=10",
            capturedRequest!.RequestUri!.ToString());
        Assert.Equal("Basic", capturedRequest.Headers.Authorization?.Scheme);

        var expectedToken = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{SecretUsername}:{SecretPassword}"));
        Assert.Equal(expectedToken, capturedRequest.Headers.Authorization?.Parameter);
        Assert.Contains(capturedRequest.Headers.Accept, h => h.MediaType == "application/json");

        Assert.Equal(ParksolDataSourceMode.Real, response.DataSourceMode);
        Assert.Single(response.Data);
        Assert.Equal(101, response.Data[0].Id);
        Assert.Equal(ParksolSpaceGroupType.Sensors, response.Data[0].ToDomainSpaceGroupType());
    }

    [Fact]
    public async Task GetSpaceGroupsAsync_When204NoContent_ReturnsEmptyCollectionWithoutThrowing()
    {
        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext",
            handler: _ => new HttpResponseMessage(HttpStatusCode.NoContent),
            out _);

        var response = await client.GetSpaceGroupsAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(response.Data);
    }

    [Fact]
    public async Task GetSpaceGroupSensorDetectorsAsync_DeserializesDocumentedConcetratorIdSpelling()
    {
        var json = """
            [
              {
                "id": 5001,
                "description": "Bay 1",
                "logicalAddress": "A-01",
                "active": true,
                "concetratorId": 77,
                "address": "1A",
                "cameraId": "",
                "mode": "TOF_DOUBLE_SIDED_DETECTOR",
                "sensorActive": true,
                "type": "REGULAR",
                "sensorOccupied": true,
                "detectorReserved": false
              }
            ]
            """;

        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext",
            handler: _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            },
            out _);

        var response = await client.GetSpaceGroupSensorDetectorsAsync(101);

        Assert.Single(response.Data);
        Assert.Equal(77, response.Data[0].ConcentratorId);
        Assert.Equal("1A", response.Data[0].Address);
    }

    [Fact]
    public async Task GetSpaceGroupStatusAsync_When401Unauthorized_ThrowsSafeExceptionAndNeverLogsSecrets()
    {
        var errorJson = """{"status":"error","message":"Invalid credentials"}""";

        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext",
            handler: _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(errorJson, Encoding.UTF8, "application/json")
            },
            out var logger);

        var ex = await Assert.ThrowsAsync<ParksolApiException>(() => client.GetSpaceGroupStatusAsync(101));

        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
        Assert.Equal(ParksolErrorCategory.Unauthorized, ex.Category);
        Assert.False(ex.IsTransient);

        var expectedBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{SecretUsername}:{SecretPassword}"));
        Assert.DoesNotContain(SecretUsername, ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SecretPassword, ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(expectedBase64, ex.Message, StringComparison.OrdinalIgnoreCase);

        foreach (var entry in logger.Messages)
        {
            Assert.DoesNotContain(SecretUsername, entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(SecretPassword, entry, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(expectedBase64, entry, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [InlineData("REST API service is disabled with this license.")]
    [InlineData("{\"status\":\"error\",\"message\":\"REST API service is disabled with this license.\"}")]
    public async Task GetConcentratorsAsync_WhenLicenseDisabled_ClassifiesLicenseDisabledNotUnauthorized(string body)
    {
        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext",
            handler: _ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
            {
                Content = new StringContent(body, Encoding.UTF8, "text/plain")
            },
            out _);

        var ex = await Assert.ThrowsAsync<ParksolApiException>(() => client.GetConcentratorsAsync(limit: 1));

        Assert.Equal(ParksolErrorCategory.LicenseDisabled, ex.Category);
        Assert.False(ex.IsTransient);
        Assert.Contains("license", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(SecretPassword, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetConcentratorsAsync_DeserializesDocumentedConcentratorFields()
    {
        var json = """
            [
              {
                "id": 13,
                "description": "ZC13",
                "logicalAddress": "F1-R",
                "active": true,
                "ipAddress": "172.16.6.13",
                "port": 8081,
                "type": "ULTRASONIC_SENSORS"
              }
            ]
            """;

        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext",
            handler: _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            },
            out _);

        var response = await client.GetConcentratorsAsync(limit: 1000);

        Assert.Single(response.Data);
        Assert.Equal(13, response.Data[0].Id);
        Assert.Equal("172.16.6.13", response.Data[0].IpAddress);
        Assert.Equal(8081, response.Data[0].Port);
        Assert.Equal("ULTRASONIC_SENSORS", response.Data[0].Type);
    }

    [Fact]
    public async Task GetSpaceGroupStatusAsync_WhenMalformedJson_ThrowsParksolApiException()
    {
        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext",
            handler: _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html>Proxy Error</html>", Encoding.UTF8, "text/html")
            },
            out _);

        var ex = await Assert.ThrowsAsync<ParksolApiException>(() => client.GetSpaceGroupStatusAsync(101));
        Assert.False(ex.IsTransient);
    }

    [Fact]
    public async Task GetSpaceGroupStatusAsync_WhenTimeoutExceedsLimit_ThrowsTransientTimeoutException()
    {
        var client = CreateClient(
            baseUrl: "https://parksol.internal.local/rest/ext",
            timeoutSeconds: 2,
            handlerAsync: async (_, ct) =>
            {
                await Task.Delay(TimeSpan.FromSeconds(10), ct);
                return new HttpResponseMessage(HttpStatusCode.OK);
            },
            out _);

        var ex = await Assert.ThrowsAsync<ParksolApiException>(() => client.GetSpaceGroupStatusAsync(101));
        Assert.Equal(HttpStatusCode.RequestTimeout, ex.StatusCode);
        Assert.True(ex.IsTransient);
    }

    private static HttpParksolApiClient CreateClient(
        string baseUrl,
        Func<HttpRequestMessage, HttpResponseMessage> handler,
        out CapturingLogger<HttpParksolApiClient> logger) =>
        CreateClient(
            baseUrl,
            timeoutSeconds: 10,
            handlerAsync: (req, _) => Task.FromResult(handler(req)),
            out logger);

    private static HttpParksolApiClient CreateClient(
        string baseUrl,
        int timeoutSeconds,
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handlerAsync,
        out CapturingLogger<HttpParksolApiClient> logger)
    {
        var options = new ParksolOptions
        {
            Mode = ParksolDataSourceMode.Real,
            BaseUrl = baseUrl,
            Username = SecretUsername,
            Password = SecretPassword,
            RequestTimeoutSeconds = timeoutSeconds
        };

        var httpClient = new HttpClient(new StubHttpMessageHandler(handlerAsync));
        logger = new CapturingLogger<HttpParksolApiClient>();
        return new HttpParksolApiClient(httpClient, new StaticOptionsMonitor<ParksolOptions>(options), logger);
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            handler(request, cancellationToken);
    }

    private sealed class StaticOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;
        public T Get(string? name) => value;
        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    public sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Api.Security;
using ParksolOccupancy.Application.Configuration;

namespace ParksolOccupancy.Tests;

public sealed class AdminApiKeyFilterTests
{
    [Fact]
    public async Task OnActionExecutionAsync_FailsClosedWith503_WhenServerApiKeyIsNotConfigured()
    {
        var filter = CreateFilter(configuredApiKey: "");
        var ctx = CreateContext(headerValue: "anything");
        var nextCalled = false;

        await filter.OnActionExecutionAsync(ctx, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(ctx, [], new object()));
        });

        Assert.False(nextCalled);
        var result = Assert.IsType<ObjectResult>(ctx.Result);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, result.StatusCode);
    }

    [Fact]
    public async Task OnActionExecutionAsync_RejectsWith401_WhenHeaderMissingOrMismatch()
    {
        var filter = CreateFilter(configuredApiKey: "correct-secret-key");

        var missingCtx = CreateContext(headerValue: null);
        await filter.OnActionExecutionAsync(missingCtx, () => throw new InvalidOperationException("Should not run"));
        Assert.IsType<UnauthorizedObjectResult>(missingCtx.Result);

        var wrongCtx = CreateContext(headerValue: "wrong-secret-key");
        await filter.OnActionExecutionAsync(wrongCtx, () => throw new InvalidOperationException("Should not run"));
        Assert.IsType<UnauthorizedObjectResult>(wrongCtx.Result);
    }

    [Fact]
    public async Task OnActionExecutionAsync_AllowsExecution_WhenValidKeyProvided()
    {
        var filter = CreateFilter(configuredApiKey: "correct-secret-key");
        var ctx = CreateContext(headerValue: "correct-secret-key");
        var nextCalled = false;

        await filter.OnActionExecutionAsync(ctx, () =>
        {
            nextCalled = true;
            return Task.FromResult(new ActionExecutedContext(ctx, [], new object()));
        });

        Assert.True(nextCalled);
        Assert.Null(ctx.Result);
    }

    private static AdminApiKeyAuthorizationFilter CreateFilter(string configuredApiKey)
    {
        var options = new AdminAuthOptions
        {
            HeaderName = "X-Admin-Api-Key",
            ApiKey = configuredApiKey
        };

        return new AdminApiKeyAuthorizationFilter(
            new StaticOptionsMonitor(options),
            NullLogger<AdminApiKeyAuthorizationFilter>.Instance);
    }

    private static ActionExecutingContext CreateContext(string? headerValue)
    {
        var httpContext = new DefaultHttpContext();
        if (headerValue is not null)
        {
            httpContext.Request.Headers["X-Admin-Api-Key"] = headerValue;
        }

        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        return new ActionExecutingContext(actionContext, [], new Dictionary<string, object?>(), new object());
    }

    private sealed class StaticOptionsMonitor(AdminAuthOptions value) : IOptionsMonitor<AdminAuthOptions>
    {
        public AdminAuthOptions CurrentValue => value;
        public AdminAuthOptions Get(string? name) => value;
        public IDisposable? OnChange(Action<AdminAuthOptions, string?> listener) => null;
    }
}

using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using ParksolOccupancy.Application.Configuration;

namespace ParksolOccupancy.Api.Security;

/// <summary>
/// Protects administrative endpoints (mapping confirmation/modification and manual sync trigger)
/// using a configurable API key header compared in constant time.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class RequireAdminApiKeyAttribute : TypeFilterAttribute
{
    public RequireAdminApiKeyAttribute() : base(typeof(AdminApiKeyAuthorizationFilter))
    {
    }
}

public sealed class AdminApiKeyAuthorizationFilter : IAsyncActionFilter
{
    private readonly IOptionsMonitor<AdminAuthOptions> _optionsMonitor;
    private readonly ILogger<AdminApiKeyAuthorizationFilter> _logger;

    public AdminApiKeyAuthorizationFilter(
        IOptionsMonitor<AdminAuthOptions> optionsMonitor,
        ILogger<AdminApiKeyAuthorizationFilter> logger)
    {
        _optionsMonitor = optionsMonitor;
        _logger = logger;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var opts = _optionsMonitor.CurrentValue;
        var headerName = string.IsNullOrWhiteSpace(opts.HeaderName) ? "X-Admin-Api-Key" : opts.HeaderName;

        // Fail closed if the server administrator has not configured an API key.
        if (string.IsNullOrWhiteSpace(opts.ApiKey))
        {
            _logger.LogWarning(
                "Rejected admin request to {Path} because AdminAuth:ApiKey is not configured.",
                context.HttpContext.Request.Path);

            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = "Admin Authentication Not Configured",
                Detail = "Set 'AdminAuth:ApiKey' via User Secrets or environment variables to enable administrative operations."
            })
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable
            };
            return;
        }

        if (!context.HttpContext.Request.Headers.TryGetValue(headerName, out var providedValues) ||
            string.IsNullOrEmpty(providedValues.FirstOrDefault()))
        {
            context.Result = new UnauthorizedObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Missing Admin API Key",
                Detail = $"Supply a valid administrative key in the '{headerName}' request header."
            });
            return;
        }

        var providedBytes = Encoding.UTF8.GetBytes(providedValues.First()!);
        var expectedBytes = Encoding.UTF8.GetBytes(opts.ApiKey);

        if (!CryptographicOperations.FixedTimeEquals(providedBytes, expectedBytes))
        {
            _logger.LogWarning(
                "Rejected invalid Admin API Key attempt on {Method} {Path}.",
                context.HttpContext.Request.Method,
                context.HttpContext.Request.Path);

            context.Result = new UnauthorizedObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status401Unauthorized,
                Title = "Invalid Admin API Key",
                Detail = "The provided administrative API key is invalid."
            });
            return;
        }

        await next();
    }
}

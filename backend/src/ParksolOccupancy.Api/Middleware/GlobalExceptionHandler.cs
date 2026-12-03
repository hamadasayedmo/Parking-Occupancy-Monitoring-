using System.Net;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ParksolOccupancy.Application.Abstractions;
using ParksolOccupancy.Application.Parksol.Models;

namespace ParksolOccupancy.Api.Middleware;

public sealed class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is DomainNotFoundException notFoundEx)
        {
            httpContext.Response.StatusCode = StatusCodes.Status404NotFound;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Resource Not Found",
                Detail = notFoundEx.Message,
                Instance = httpContext.Request.Path
            }, cancellationToken);
            return true;
        }

        if (exception is DomainConflictException conflictEx)
        {
            httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
            await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Business Rule Conflict",
                Detail = conflictEx.Message,
                Instance = httpContext.Request.Path
            }, cancellationToken);
            return true;
        }

        if (exception is ParksolApiException parksolEx)
        {
            var statusCode = parksolEx.StatusCode switch
            {
                HttpStatusCode.NotFound => StatusCodes.Status404NotFound,
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => StatusCodes.Status502BadGateway,
                HttpStatusCode.RequestTimeout => StatusCodes.Status504GatewayTimeout,
                _ => StatusCodes.Status502BadGateway
            };

            var problem = new ProblemDetails
            {
                Status = statusCode,
                Title = "Parksol Integration Error",
                Detail = parksolEx.Message,
                Instance = httpContext.Request.Path
            };
            problem.Extensions["parksolEndpoint"] = parksolEx.EndpointPath;
            problem.Extensions["isTransient"] = parksolEx.IsTransient;
            problem.Extensions["errorCategory"] = parksolEx.Category.ToString();

            httpContext.Response.StatusCode = statusCode;
            await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
            return true;
        }

        _logger.LogError(exception, "Unhandled exception on {Method} {Path}.", httpContext.Request.Method, httpContext.Request.Path);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status500InternalServerError,
            Title = "Internal Server Error",
            Detail = "An unexpected error occurred while processing the request.",
            Instance = httpContext.Request.Path
        }, cancellationToken);
        return true;
    }
}

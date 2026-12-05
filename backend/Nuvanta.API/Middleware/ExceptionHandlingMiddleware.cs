using Microsoft.AspNetCore.Mvc;

namespace Nuvanta.API.Middleware;

public class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Nuvanta.Domain.Exceptions.ConcurrencyConflictException ex) when (!context.Response.HasStarted)
        {
            _logger.LogInformation(ex, "Concurrency conflict on {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            var conflict = new ProblemDetails { Status = 409, Title = "Conflict", Detail = ex.Message };
            conflict.Extensions["code"] = "CONCURRENCY_CONFLICT";
            conflict.Extensions["traceId"] = context.TraceIdentifier;
            await context.Response.WriteAsJsonAsync(conflict, options: null, contentType: "application/problem+json");
        }
        catch (Nuvanta.Domain.Exceptions.UniqueViolationException ex) when (!context.Response.HasStarted)
        {
            _logger.LogInformation(ex, "Unique violation on {Method} {Path}", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            var duplicate = new ProblemDetails { Status = 409, Title = "Conflict", Detail = ex.Message };
            duplicate.Extensions["code"] = "DUPLICATE";
            duplicate.Extensions["traceId"] = context.TraceIdentifier;
            await context.Response.WriteAsJsonAsync(duplicate, options: null, contentType: "application/problem+json");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/problem+json";

            var problem = new ProblemDetails
            {
                Status = 500,
                Title = "An unexpected error occurred.",
                Detail = _env.IsDevelopment() ? ex.ToString() : null
            };
            problem.Extensions["code"] = "INTERNAL_ERROR";
            problem.Extensions["traceId"] = context.TraceIdentifier;
            await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
        }
    }
}

using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Filters;

/// <summary>Marks an endpoint whose request content must not be written to the audit log.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class SkipAuditAttribute : Attribute { }

/// <summary>
/// Writes one audit row for every successful state-changing request (POST/PUT/PATCH/DELETE) of an
/// authenticated user: who, when, which entity, which action and the (redacted) request arguments.
/// A failure to write the audit row never fails the business request; it is logged instead.
/// </summary>
public sealed class AuditActionFilter : IAsyncActionFilter
{
    private static readonly HashSet<string> Mutating = new(StringComparer.OrdinalIgnoreCase) { "POST", "PUT", "PATCH", "DELETE" };

    private readonly IAuditWriter _audit;
    private readonly ILogger<AuditActionFilter> _logger;

    /// <summary>
    /// Creates the filter.
    /// </summary>
    /// <param name="audit">The audit writer.</param>
    /// <param name="logger">The logger.</param>
    public AuditActionFilter(IAuditWriter audit, ILogger<AuditActionFilter> logger)
    {
        _audit = audit;
        _logger = logger;
    }

    /// <summary>
    /// Writes an audit row after a successful action that changes data. A failure to audit is logged and never breaks the request.
    /// </summary>
    /// <param name="context">The action context.</param>
    /// <param name="next">The next step of the pipeline.</param>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var executed = await next();

        // endpoints marked [SkipAudit] (the chat: message text is not stored) are not logged
        if (context.ActionDescriptor.EndpointMetadata.OfType<SkipAuditAttribute>().Any()) return;

        var http = context.HttpContext;
        if (!Mutating.Contains(http.Request.Method) || http.User.Identity?.IsAuthenticated != true) return;
        if (executed.Exception is not null && !executed.ExceptionHandled) return;

        // A refused attempt (403: maker-checker, privilege escalation, wrong scope) is audited too, as "<Controller>.<Action>.Denied".
        var denied = executed.Result is ObjectResult { StatusCode: StatusCodes.Status403Forbidden };
        if (!denied)
        {
            if (executed.Result is not ObjectResult { StatusCode: null or (>= 200 and < 300) } and not StatusCodeResult) return;
            if (executed.Result is StatusCodeResult { StatusCode: < 200 or >= 300 }) return;
        }

        try
        {
            var descriptor = context.ActionDescriptor as ControllerActionDescriptor;
            var controller = descriptor?.ControllerName ?? "Unknown";
            var action = descriptor?.ActionName ?? http.Request.Method;

            var args = context.ActionArguments
                .Where(a => a.Value is not CancellationToken)
                .ToDictionary(a => a.Key, a => a.Value);

            string? values = args.Count == 0 ? null : JsonSerializer.Serialize(args);
            if (denied)
            {
                var code = (executed.Result as ObjectResult)?.Value is Microsoft.AspNetCore.Mvc.ProblemDetails p && p.Extensions.TryGetValue("code", out var c) ? c?.ToString() : null;
                values = JsonSerializer.Serialize(new { deniedCode = code ?? "FORBIDDEN", request = args });
            }

            await _audit.WriteAsync(new AuditEntry(
                ActionType: denied ? $"{controller}.{action}.Denied" : $"{controller}.{action}",
                EntityType: controller,
                EntityId: ResolveEntityId(context, denied ? null : executed.Result),
                NewValues: values), http.RequestAborted);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not write audit entry for {Path}", http.Request.Path);
        }
    }

    private static int? ResolveEntityId(ActionExecutingContext context, IActionResult? result)
    {
        foreach (var (key, value) in context.RouteData.Values)
            if (key.EndsWith("id", StringComparison.OrdinalIgnoreCase) && int.TryParse(value?.ToString(), out var routeId))
                return routeId;

        if (result is ObjectResult { Value: { } body })
            return FindId(body) ?? FindId(body.GetType().GetProperties()
                .Select(p => p.GetValue(body)).FirstOrDefault(v => v is not null && !v.GetType().IsPrimitive && v is not string));
        return null;
    }

    private static int? FindId(object? obj)
    {
        if (obj is null) return null;
        var prop = obj.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(p => p.PropertyType == typeof(int) && p.Name.EndsWith("ID", StringComparison.OrdinalIgnoreCase));
        return prop?.GetValue(obj) as int?;
    }
}

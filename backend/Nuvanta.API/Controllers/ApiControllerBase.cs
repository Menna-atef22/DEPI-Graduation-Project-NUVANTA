using Microsoft.AspNetCore.Mvc;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>
/// Base for business controllers. Identity (user, company) always comes from the validated JWT,
/// never from the query string or the request body.
/// </summary>
[ApiController]
public abstract class ApiControllerBase : ControllerBase
{
    private ICurrentUserService? _currentUser;

    private ICurrentUserService Current =>
        _currentUser ??= HttpContext.RequestServices.GetRequiredService<ICurrentUserService>();

    /// <summary>Authenticated user id from the JWT. Endpoints are authorized, so this is always present.</summary>
    protected int CurrentUserId => Current.UserId
        ?? throw new InvalidOperationException("Authenticated request without a uid claim.");

    /// <summary>Company of the authenticated user from the JWT.</summary>
    protected int CurrentCompanyId => Current.CompanyId
        ?? throw new InvalidOperationException("Authenticated request without a company_id claim.");

    /// <summary>
    /// Turns a failed service result into a ProblemDetails response (<c>application/problem+json</c>) with the stable error code and the trace id.
    /// </summary>
    /// <param name="code">The stable error code, for example <c>NOT_FOUND</c>.</param>
    /// <param name="message">The message for the client.</param>
    /// <returns>The HTTP result with the status chosen for the code.</returns>
    protected ObjectResult ToError(string code, string message)
    {
        var status = code switch
        {
            "NOT_FOUND" => StatusCodes.Status404NotFound,
            "FORBIDDEN" or "MAKER_CANNOT_APPROVE" => StatusCodes.Status403Forbidden,
            "INVALID_STATE" or "BUDGET_EXCEEDED" or "CONFLICT" or "EMAIL_IN_USE" or "HIERARCHY_CYCLE" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        var problem = new ProblemDetails { Status = status, Title = message, Detail = message };
        problem.Extensions["code"] = code;
        problem.Extensions["errorCode"] = code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return StatusCode(status, problem);
    }

    /// <summary>
    /// Returns the value of a successful result, or the error response of a failed one.
    /// </summary>
    /// <param name="result">The service result.</param>
    /// <typeparam name="T">The value type.</typeparam>
    /// <returns>200 with the value, or the error response.</returns>
    protected ActionResult<T> Respond<T>(Nuvanta.Application.Services.GenericResult<T> result) =>
        result.IsSuccess ? Ok(result.Value) : ToError(result.ErrorCode!, result.Error!);
}

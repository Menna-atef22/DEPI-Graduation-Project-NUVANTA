using System.Text.Json;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Nuvanta.API.Filters;

/// <summary>
/// Runs the FluentValidation validator (if any) of every action argument and answers 400 with the standard
/// error contract: { title, status, code: "VALIDATION_ERROR", traceId, errors: { "items[0].quantity": [...] } }.
/// </summary>
public sealed class ValidationActionFilter : IAsyncActionFilter
{
    private readonly IServiceProvider _services;
    /// <summary>
    /// Creates the filter.
    /// </summary>
    /// <param name="services">The service provider used to find validators.</param>
    public ValidationActionFilter(IServiceProvider services) => _services = services;

    /// <summary>
    /// Validates every request body with its FluentValidation validator and returns a 400 ProblemDetails before the action runs when it is invalid.
    /// </summary>
    /// <param name="context">The action context.</param>
    /// <param name="next">The next step of the pipeline.</param>
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, List<string>>();

        foreach (var argument in context.ActionArguments.Values)
        {
            if (argument is null) continue;
            var validatorType = typeof(IValidator<>).MakeGenericType(argument.GetType());
            if (_services.GetService(validatorType) is not IValidator validator) continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument), context.HttpContext.RequestAborted);
            foreach (var failure in result.Errors)
            {
                var key = CamelCase(failure.PropertyName);
                if (!errors.TryGetValue(key, out var list)) errors[key] = list = new List<string>();
                list.Add(failure.ErrorMessage);
            }
        }

        if (errors.Count == 0)
        {
            await next();
            return;
        }

        var problem = new ValidationProblemDetails(errors.ToDictionary(e => e.Key, e => e.Value.ToArray()))
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed"
        };
        problem.Extensions["code"] = "VALIDATION_ERROR";
        problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
        context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status400BadRequest, ContentTypes = { "application/problem+json" } };
    }

    // "Items[0].Quantity" -> "items[0].quantity"
    private static string CamelCase(string path)
        => string.Join('.', path.Split('.').Select(p => p.Length == 0 ? p : JsonNamingPolicy.CamelCase.ConvertName(p)));
}

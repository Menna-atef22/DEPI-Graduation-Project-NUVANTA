using FluentValidation;
using Nuvanta.API.Extensions;
using Nuvanta.API.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(options =>
{
    options.Filters.Add<Nuvanta.API.Filters.ValidationActionFilter>();
    options.Filters.Add<Nuvanta.API.Filters.AuditActionFilter>();
})
// malformed JSON / binding errors use the same error contract as the validators
.ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
{
    var problem = new Microsoft.AspNetCore.Mvc.ValidationProblemDetails(ctx.ModelState)
    {
        Status = StatusCodes.Status400BadRequest,
        Title = "Validation failed"
    };
    problem.Extensions["code"] = "VALIDATION_ERROR";
    problem.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
    return new Microsoft.AspNetCore.Mvc.ObjectResult(problem)
    {
        StatusCode = StatusCodes.Status400BadRequest,
        ContentTypes = { "application/problem+json" }
    };
});
builder.Services.AddValidatorsFromAssemblyContaining<Nuvanta.Application.Validators.CreatePaymentDtoValidator>();
builder.Services.AddOpenApi(options =>
    options.AddDocumentTransformer((document, _, _) =>
    {
        // "Authorize" button in Swagger UI: paste the access token from /api/v1/auth/login
        document.Components ??= new Microsoft.OpenApi.OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, Microsoft.OpenApi.IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new Microsoft.OpenApi.OpenApiSecurityScheme
        {
            Type = Microsoft.OpenApi.SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "JWT access token"
        };
        document.Security ??= new List<Microsoft.OpenApi.OpenApiSecurityRequirement>();
        document.Security.Add(new Microsoft.OpenApi.OpenApiSecurityRequirement
        {
            [new Microsoft.OpenApi.OpenApiSecuritySchemeReference("Bearer", document)] = new List<string>()
        });
        return Task.CompletedTask;
    }));
builder.Services.AddNuvantaServices(builder.Configuration);
builder.Services.AddNuvantaAuthentication(builder.Configuration);
builder.Services.AddNuvantaCors(builder.Configuration);

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Nuvanta API v1"));
}

app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseRateLimiter();   // after authentication so per-user limits can read the token
app.UseAuthorization();
app.MapControllers();

app.Run();

// Lets the integration tests host the API in memory (WebApplicationFactory<Program>).
public partial class Program { }

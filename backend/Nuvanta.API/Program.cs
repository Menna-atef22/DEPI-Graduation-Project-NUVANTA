using Nuvanta.API.Authentication;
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
// Behind a reverse proxy (the nginx container) every request arrives from the proxy's address. With this switched on the
// real client address from X-Forwarded-For is used instead, so the per-IP rate limits and the audit IP are per client.
// OFF by default: when the API is reachable directly, anyone could forge that header. Only the LAST hop is trusted
// (ForwardLimit = 1), i.e. the address the proxy itself appended.
if (builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
{
    builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
                             | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
        o.ForwardLimit = 1;
        o.KnownIPNetworks.Clear();   // the proxy is on a private container network that the API trusts
        o.KnownProxies.Clear();
    });
}
builder.Services.AddNuvantaServices(builder.Configuration);
builder.Services.AddNuvantaAuthentication(builder.Configuration);
builder.Services.AddNuvantaCors(builder.Configuration, builder.Environment);

var app = builder.Build();

if (builder.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
    app.UseForwardedHeaders();   // first, so everything after it (rate limiter, audit) sees the client address

app.UseMiddleware<ExceptionHandlingMiddleware>();

// Browsers and proxies must never keep an API answer: it can hold private business data (Stage 9: "do not cache authenticated
// API responses"). Set just before the response starts so every answer is covered, including errors from the middleware.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.Pragma = "no-cache";
            return Task.CompletedTask;
        });
    await next();
});

// HTTPS only outside local development: tell browsers to keep using it (the header is only sent on HTTPS requests).
if (!app.Environment.IsDevelopment())
    app.UseHsts();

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
/// <summary>The application entry point. This partial declaration also lets the integration tests start the API.</summary>
public partial class Program { }

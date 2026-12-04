using Nuvanta.API.Extensions;
using Nuvanta.API.Middleware;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(options => options.Filters.Add<Nuvanta.API.Filters.AuditActionFilter>());
builder.Services.AddOpenApi();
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
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

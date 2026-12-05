using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Nuvanta.Infrastructure.Persistence;

namespace Nuvanta.IntegrationTests;

/// <summary>The real API (real pipeline, auth, filters, controllers) hosted in memory with an EF in-memory database.</summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string JwtKey = "integration-test-key-integration-test-key-123";
    private readonly string _dbName = "nuvanta-" + Guid.NewGuid();

    public ApiFactory()
    {
        // read by Program before the host is built
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", "Server=unused;Database=unused");
        Environment.SetEnvironmentVariable("Jwt__Key", JwtKey);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureServices(services =>
        {
            // swap SQL Server for the in-memory provider
            foreach (var d in services.Where(d => d.ServiceType == typeof(NuvantaDbContext)
                         || (d.ServiceType.IsGenericType && d.ServiceType.GenericTypeArguments.Contains(typeof(NuvantaDbContext)))).ToList())
                services.Remove(d);
            services.AddDbContext<NuvantaDbContext>(o => o
                .UseInMemoryDatabase(_dbName)
                // the in-memory provider has no transactions; the real SQL Server path uses them
                .ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
        });
    }

    public void Seed(Action<NuvantaDbContext> seed)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NuvantaDbContext>();
        seed(db);
        db.SaveChanges();
    }

    /// <summary>A client carrying a valid token with the given identity and permission claims.</summary>
    /// <summary>Like <see cref="ClientFor(int,int,string[])"/> but with roles and a department, so the data scope applies.</summary>
    public HttpClient ClientWithRole(int userId, int companyId, string role, int? departmentId, params string[] permissions)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(userId, companyId, new[] { role }, departmentId, permissions));
        return client;
    }

    public HttpClient ClientFor(int userId, int companyId, params string[] permissions)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", Token(userId, companyId, permissions));
        return client;
    }

    public static string Token(int userId, int companyId, params string[] permissions)
        => Token(userId, companyId, null, null, permissions);

    /// <summary>A token that also carries role names (they decide the data scope) and a department.</summary>
    public static string Token(int userId, int companyId, string[]? roles, int? departmentId, params string[] permissions)
    {
        var claims = new List<Claim>
        {
            new("uid", userId.ToString()), new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new("company_id", companyId.ToString()), new("email", $"u{userId}@test.com"),
        };
        if (departmentId is not null) claims.Add(new Claim("department_id", departmentId.Value.ToString()));
        claims.AddRange((roles ?? Array.Empty<string>()).Select(r => new Claim(ClaimTypes.Role, r)));
        claims.AddRange(permissions.Select(p => new Claim("permission", p)));
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtKey)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken("Nuvanta.API", "Nuvanta.Client", claims, expires: DateTime.UtcNow.AddMinutes(10), signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

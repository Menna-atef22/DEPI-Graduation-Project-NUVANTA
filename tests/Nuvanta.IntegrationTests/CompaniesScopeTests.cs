using System.Net;
using System.Text.Json;
using Nuvanta.Domain.Entities;

namespace Nuvanta.IntegrationTests;

public class CompaniesScopeTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public CompaniesScopeTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Seed(db =>
        {
            if (db.Companies.Any()) return;
            db.Companies.AddRange(new Company { CompanyID = 1, CompanyName = "Mine", CurrencyCode = "EGP", IsActive = true },
                                  new Company { CompanyID = 2, CompanyName = "Theirs", CurrencyCode = "EGP", IsActive = true });
            db.Departments.AddRange(new Department { DepartmentID = 1, CompanyID = 1, DepartmentName = "A" },
                                    new Department { DepartmentID = 2, CompanyID = 2, DepartmentName = "B" });
        });
    }

    [Fact]
    public async Task Companies_endpoints_never_reveal_another_company()
    {
        var client = _factory.ClientFor(7, 1, "Company.View");

        var list = JsonDocument.Parse(await client.GetStringAsync("/api/v1/companies")).RootElement;
        Assert.Equal(new[] { "Mine" }, list.EnumerateArray().Select(c => c.GetProperty("companyName").GetString()));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/companies/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/companies/2")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/v1/companies/1/departments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/v1/companies/2/departments")).StatusCode);
    }
}

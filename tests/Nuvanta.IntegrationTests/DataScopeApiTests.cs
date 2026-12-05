using System.Net;
using System.Text.Json;
using Nuvanta.Domain.Entities;

namespace Nuvanta.IntegrationTests;

/// <summary>Data scope over HTTP: same endpoint, different roles, different answers.</summary>
public class DataScopeApiTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public DataScopeApiTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Seed(db =>
        {
            if (db.Companies.Any()) return;
            db.Companies.Add(new Company { CompanyID = 1, CompanyName = "A", CurrencyCode = "EGP", IsActive = true });
            db.Departments.AddRange(new Department { DepartmentID = 10, CompanyID = 1, DepartmentName = "IT" }, new Department { DepartmentID = 20, CompanyID = 1, DepartmentName = "Finance" });
            db.Roles.AddRange(
                new Role { RoleID = 1, CompanyID = 1, RoleName = "Employee", DataScope = "Own" },
                new Role { RoleID = 2, CompanyID = 1, RoleName = "IT Manager", DataScope = "Department" },
                new Role { RoleID = 3, CompanyID = 1, RoleName = "CFO", DataScope = "Company" });
            db.Users.AddRange(
                new User { UserID = 5, CompanyID = 1, DepartmentID = 10, FirstName = "Emp", LastName = "One", Email = "e1@x.com", IsActive = true },
                new User { UserID = 6, CompanyID = 1, DepartmentID = 10, FirstName = "Emp", LastName = "Two", Email = "e2@x.com", IsActive = true },
                new User { UserID = 7, CompanyID = 1, DepartmentID = 20, FirstName = "Fin", LastName = "Three", Email = "f3@x.com", IsActive = true });
            db.PurchaseRequests.AddRange(
                new PurchaseRequest { PurchaseRequestID = 1, CompanyID = 1, RequestedBy = 5, DepartmentID = 10, BudgetID = 1, Status = "Submitted", Justification = "mine", RequestDate = DateTime.UtcNow },
                new PurchaseRequest { PurchaseRequestID = 2, CompanyID = 1, RequestedBy = 6, DepartmentID = 10, BudgetID = 1, Status = "Submitted", Justification = "colleague", RequestDate = DateTime.UtcNow },
                new PurchaseRequest { PurchaseRequestID = 3, CompanyID = 1, RequestedBy = 7, DepartmentID = 20, BudgetID = 1, Status = "Submitted", Justification = "finance", RequestDate = DateTime.UtcNow });
        });
    }

    private static async Task<int[]> RequestIds(HttpClient client)
    {
        var body = JsonDocument.Parse(await client.GetStringAsync("/api/v1/purchase-requests")).RootElement;
        return body.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("purchaseRequestID").GetInt32()).OrderBy(i => i).ToArray();
    }

    [Fact]
    public async Task An_employee_sees_only_their_own_requests_and_gets_404_for_the_rest()
    {
        var employee = _factory.ClientWithRole(5, 1, "Employee", 10, "Request.View");

        Assert.Equal(new[] { 1 }, await RequestIds(employee));
        Assert.Equal(HttpStatusCode.OK, (await employee.GetAsync("/api/v1/purchase-requests/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await employee.GetAsync("/api/v1/purchase-requests/2")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await employee.GetAsync("/api/v1/purchase-requests/3")).StatusCode);
    }

    [Fact]
    public async Task A_department_manager_sees_their_department_and_the_cfo_sees_everything()
    {
        var manager = _factory.ClientWithRole(8, 1, "IT Manager", 10, "Request.View");
        Assert.Equal(new[] { 1, 2 }, await RequestIds(manager));
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync("/api/v1/purchase-requests/3")).StatusCode);

        var cfo = _factory.ClientWithRole(9, 1, "CFO", 20, "Request.View");
        Assert.Equal(new[] { 1, 2, 3 }, await RequestIds(cfo));
    }

    [Fact]
    public async Task A_token_without_a_known_role_gets_the_narrowest_scope()
    {
        // permission claims alone grant no extra reach: with no role the user is "Own"
        var client = _factory.ClientFor(5, 1, "Request.View");
        Assert.Equal(new[] { 1 }, await RequestIds(client));
    }

    [Fact]
    public async Task Users_are_listed_within_scope_too()
    {
        var employee = _factory.ClientWithRole(5, 1, "Employee", 10, "Users.View");
        var own = JsonDocument.Parse(await employee.GetStringAsync("/api/v1/users")).RootElement;
        Assert.Equal(new[] { 5 }, own.GetProperty("items").EnumerateArray().Select(u => u.GetProperty("userID").GetInt32()));

        var manager = _factory.ClientWithRole(8, 1, "IT Manager", 10, "Users.View");
        var dept = JsonDocument.Parse(await manager.GetStringAsync("/api/v1/users")).RootElement;
        Assert.Equal(new[] { 5, 6 }, dept.GetProperty("items").EnumerateArray().Select(u => u.GetProperty("userID").GetInt32()).OrderBy(i => i));
        Assert.Equal(HttpStatusCode.NotFound, (await manager.GetAsync("/api/v1/users/7")).StatusCode);
    }
}

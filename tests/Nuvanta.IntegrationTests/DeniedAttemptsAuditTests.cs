using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Nuvanta.Domain.Entities;
using Nuvanta.Infrastructure.Persistence;

namespace Nuvanta.IntegrationTests;

/// <summary>Stage 8: "a user attempts to grant themselves a privileged role" is rejected AND audited.</summary>
public class DeniedAttemptsAuditTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    public DeniedAttemptsAuditTests(ApiFactory factory)
    {
        _factory = factory;
        _factory.Seed(db =>
        {
            if (db.Companies.Any()) return;
            db.Companies.Add(new Company { CompanyID = 1, CompanyName = "A", CurrencyCode = "EGP", IsActive = true });
            db.Roles.AddRange(new Role { RoleID = 1, CompanyID = 1, RoleName = "Platform Administrator", HierarchyLevel = 0, IsTechnicalOnly = true, DataScope = "All" },
                              new Role { RoleID = 2, CompanyID = 1, RoleName = "CEO", HierarchyLevel = 1, DataScope = "Company" });
            db.Users.Add(new User { UserID = 7, CompanyID = 1, FirstName = "Admin", LastName = "One", Email = "a@x.com", IsActive = true });
            db.UserRoles.Add(new UserRole { UserID = 7, RoleID = 1 });
        });
    }

    [Fact]
    public async Task An_admin_giving_themselves_the_ceo_role_is_refused_with_403_and_the_attempt_is_in_the_audit_log()
    {
        var admin = _factory.ClientWithRole(7, 1, "Platform Administrator", null, "Users.Manage");

        var response = await admin.PutAsJsonAsync("/api/v1/users/7/roles", new { roleIds = new[] { 2 } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NuvantaDbContext>();
        var row = Assert.Single(db.AuditLogs.Where(l => l.ActionType.EndsWith(".Denied")));
        Assert.Equal("Users.ReplaceRoles.Denied", row.ActionType);
        Assert.Equal(7, row.UserID);
        Assert.Equal(7, row.EntityID);
        Assert.Contains("FORBIDDEN", row.NewValues);
        Assert.Contains("roleIds", row.NewValues, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_successful_change_is_still_audited_as_before_and_is_not_marked_denied()
    {
        var admin = _factory.ClientWithRole(7, 1, "Platform Administrator", null, "Users.Manage");
        var ok = await admin.PutAsJsonAsync("/api/v1/users/7/manager", new { managerUserID = (int?)null });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NuvantaDbContext>();
        Assert.Contains(db.AuditLogs, l => l.ActionType == "Users.AssignManager");
        Assert.DoesNotContain(db.AuditLogs, l => l.ActionType == "Users.AssignManager.Denied");
    }
}

using Microsoft.AspNetCore.Identity;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Nobody changes a user who outranks them; nobody changes their own roles.</summary>
public class UserRankGuardTests
{
    private static (UserManagementService Service, InMemoryUnitOfWork Uow) Setup(int callerId, params string[] callerRoles)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Role>().AddRange(new[]
        {
            new Role { RoleID = 1, CompanyID = 1, RoleName = "Platform Administrator", HierarchyLevel = 0, IsTechnicalOnly = true },
            new Role { RoleID = 2, CompanyID = 1, RoleName = "CEO", HierarchyLevel = 1 },
            new Role { RoleID = 3, CompanyID = 1, RoleName = "Finance Manager", HierarchyLevel = 3 },
            new Role { RoleID = 4, CompanyID = 1, RoleName = "Accountant", HierarchyLevel = 4 },
            new Role { RoleID = 5, CompanyID = 1, RoleName = "Employee", HierarchyLevel = 5 },
        });
        uow.Set<User>().AddRange(new[]
        {
            new User { UserID = 10, CompanyID = 1, FirstName = "Chief", LastName = "Exec", Email = "ceo@x.com", IsActive = true },
            new User { UserID = 20, CompanyID = 1, FirstName = "Fin", LastName = "Boss", Email = "fm@x.com", IsActive = true },
            new User { UserID = 21, CompanyID = 1, FirstName = "Fin", LastName = "Peer", Email = "fm2@x.com", IsActive = true },
            new User { UserID = 30, CompanyID = 1, FirstName = "Acc", LastName = "Ountant", Email = "acc@x.com", IsActive = true },
            new User { UserID = 99, CompanyID = 1, FirstName = "Tech", LastName = "Admin", Email = "admin@x.com", IsActive = true },
        });
        uow.Set<UserRole>().AddRange(new[]
        {
            new UserRole { UserID = 10, RoleID = 2 }, new UserRole { UserID = 20, RoleID = 3 }, new UserRole { UserID = 21, RoleID = 3 },
            new UserRole { UserID = 30, RoleID = 4 }, new UserRole { UserID = 99, RoleID = 1 },
        });
        var caller = new FakeUser { UserId = callerId, CompanyId = 1, Roles = callerRoles };
        return (new UserManagementService(uow, new PasswordHasher<User>(), caller, Scopes.WholeCompany(callerId)), uow);
    }

    private static UpdateUserDto Edit(string email) => new(null, null, null, "X", "Y", email);

    [Fact]
    public async Task A_finance_manager_cannot_touch_the_ceo_in_any_way()
    {
        var (service, _) = Setup(20, "Finance Manager");

        Assert.Equal("FORBIDDEN", (await service.UpdateAsync(10, Edit("ceo@evil.com"))).ErrorCode);          // changing the email would allow a password-reset takeover
        Assert.Equal("FORBIDDEN", (await service.SetActiveAsync(10, false)).ErrorCode);
        Assert.Equal("FORBIDDEN", (await service.ReplaceRolesAsync(10, new ReplaceUserRolesDto(new[] { 5 }))).ErrorCode);
        Assert.Equal("FORBIDDEN", (await service.AssignManagerAsync(10, new AssignManagerDto(20))).ErrorCode);
    }

    [Fact]
    public async Task A_finance_manager_can_manage_a_junior_and_a_peer()
    {
        var (service, _) = Setup(20, "Finance Manager");

        Assert.True((await service.UpdateAsync(30, Edit("acc.new@x.com"))).IsSuccess);
        Assert.True((await service.SetActiveAsync(30, false)).IsSuccess);
        Assert.True((await service.AssignManagerAsync(30, new AssignManagerDto(20))).IsSuccess);
        Assert.True((await service.UpdateAsync(21, Edit("peer.new@x.com"))).IsSuccess);   // equal rank is allowed
    }

    [Fact]
    public async Task A_technical_administrator_manages_everyone_but_not_their_own_roles()
    {
        var (service, _) = Setup(99, "Platform Administrator");

        Assert.True((await service.UpdateAsync(10, Edit("ceo.new@x.com"))).IsSuccess);
        Assert.True((await service.ReplaceRolesAsync(30, new ReplaceUserRolesDto(new[] { 5 }))).IsSuccess);
        Assert.Equal("FORBIDDEN", (await service.ReplaceRolesAsync(99, new ReplaceUserRolesDto(new[] { 2 }))).ErrorCode);   // an admin cannot make themselves CEO
    }

    [Fact]
    public async Task Nobody_can_change_their_own_roles()
    {
        var (service, uow) = Setup(30, "Accountant");
        var denied = await service.ReplaceRolesAsync(30, new ReplaceUserRolesDto(new[] { 4, 5 }));

        Assert.Equal("FORBIDDEN", denied.ErrorCode);
        Assert.Single(uow.Set<UserRole>(), ur => ur.UserID == 30);
    }
}

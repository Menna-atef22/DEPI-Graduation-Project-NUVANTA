using Nuvanta.Application.Common.Security;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Data scope: Own / Department / Company inside one company (company isolation itself is tested elsewhere).</summary>
public class DataScopeTests
{
    // ---------- turning roles into a scope ----------
    private static async Task<DataScope> ScopeOf(string[] roles, int? department = null, params string[] permissions)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Role>().AddRange(new[]
        {
            new Role { RoleID = 1, CompanyID = 1, RoleName = "Platform Administrator", DataScope = "All" },
            new Role { RoleID = 2, CompanyID = 1, RoleName = "CEO", DataScope = "Company" },
            new Role { RoleID = 3, CompanyID = 1, RoleName = "IT Manager", DataScope = "Department" },
            new Role { RoleID = 4, CompanyID = 1, RoleName = "Warehouse Officer", DataScope = "Warehouse" },
            new Role { RoleID = 5, CompanyID = 1, RoleName = "Employee", DataScope = "Own" },
            new Role { RoleID = 6, CompanyID = 1, RoleName = "Mystery", DataScope = null },
            new Role { RoleID = 7, CompanyID = 2, RoleName = "CEO", DataScope = "All" },   // another company's role of the same name
        });
        // department 10 has children 11 and 12; 12 has a child 13; 20 is unrelated
        uow.Set<Department>().AddRange(new[]
        {
            new Department { DepartmentID = 10, CompanyID = 1, DepartmentName = "IT" },
            new Department { DepartmentID = 11, CompanyID = 1, DepartmentName = "Support", ParentDepartmentID = 10 },
            new Department { DepartmentID = 12, CompanyID = 1, DepartmentName = "Dev", ParentDepartmentID = 10 },
            new Department { DepartmentID = 13, CompanyID = 1, DepartmentName = "Web", ParentDepartmentID = 12 },
            new Department { DepartmentID = 20, CompanyID = 1, DepartmentName = "Finance" },
        });
        var user = new FakeUser { UserId = 5, CompanyId = 1, DepartmentId = department, Roles = roles, Permissions = permissions };
        return await new DataScopeService(uow, user).GetAsync();
    }

    [Theory]
    [InlineData("Platform Administrator", DataScopeLevel.All)]
    [InlineData("CEO", DataScopeLevel.Company)]
    [InlineData("IT Manager", DataScopeLevel.Department)]
    [InlineData("Warehouse Officer", DataScopeLevel.Department)]   // no warehouse assignments exist, so Warehouse behaves like Department
    [InlineData("Employee", DataScopeLevel.Own)]
    [InlineData("Mystery", DataScopeLevel.Own)]                    // no scope recorded: least privilege
    [InlineData("Not a real role", DataScopeLevel.Own)]
    public async Task A_role_maps_to_its_scope_and_unknown_means_own(string role, DataScopeLevel expected)
        => Assert.Equal(expected, (await ScopeOf(new[] { role })).Level);

    [Fact]
    public async Task With_several_roles_the_widest_wins_and_a_user_without_roles_is_own()
    {
        Assert.Equal(DataScopeLevel.Department, (await ScopeOf(new[] { "Employee", "IT Manager" })).Level);
        Assert.Equal(DataScopeLevel.Company, (await ScopeOf(new[] { "Employee", "IT Manager", "CEO" })).Level);
        Assert.Equal(DataScopeLevel.Own, (await ScopeOf(Array.Empty<string>())).Level);
    }

    [Fact]
    public async Task A_role_of_another_company_is_never_used()
    {
        // company 2's "CEO" is All; company 1's is Company: the caller is in company 1
        Assert.Equal(DataScopeLevel.Company, (await ScopeOf(new[] { "CEO" })).Level);
    }

    [Fact]
    public async Task The_departments_of_a_scope_are_the_users_own_and_everything_below_it()
    {
        var scope = await ScopeOf(new[] { "IT Manager" }, department: 10);
        Assert.Equal(new[] { 10, 11, 12, 13 }, scope.DepartmentIds.OrderBy(i => i));
        Assert.DoesNotContain(20, scope.DepartmentIds);
    }

    [Fact]
    public void Allows_follows_the_level()
    {
        var own = new DataScope(DataScopeLevel.Own, 5, new HashSet<int> { 10 }, Array.Empty<string>());
        Assert.True(own.Allows(5, 99));          // my own record, whatever the department
        Assert.False(own.Allows(6, 10));         // somebody else's, even in my department

        var department = new DataScope(DataScopeLevel.Department, 5, new HashSet<int> { 10, 11 }, Array.Empty<string>());
        Assert.True(department.Allows(6, 11));
        Assert.False(department.Allows(6, 20));
        Assert.False(department.Allows(6, null));

        var company = new DataScope(DataScopeLevel.Company, 5, new HashSet<int>(), Array.Empty<string>());
        Assert.True(company.Allows(6, 20));
    }

    // ---------- purchase requests ----------
    private static PurchaseRequest Request(int id, int by, int dept, string status = "Submitted") => new()
    {
        PurchaseRequestID = id, CompanyID = 1, RequestedBy = by, DepartmentID = dept, BudgetID = 1, Status = status, Justification = "x", RequestDate = DateTime.UtcNow
    };

    private static (PurchaseRequestService Service, InMemoryUnitOfWork Uow) Requests(FixedScope scope, int userId = 5)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<PurchaseRequest>().AddRange(new[]
        {
            Request(1, by: 5, dept: 10),                       // mine
            Request(2, by: 6, dept: 10),                       // a colleague in my department
            Request(3, by: 7, dept: 20),                       // another department
            Request(4, by: 8, dept: 20, status: "Approved"),   // another department, already approved
            Request(5, by: 9, dept: 20, status: "PendingApproval"),
        });
        return (new PurchaseRequestService(uow, new FakeUser { UserId = userId, CompanyId = 1 }, new RecordingNotifications(), scope), uow);
    }

    private static async Task<int[]> ListedIds(PurchaseRequestService s)
        => (await s.GetPagedAsync(1, null, null, null, null, null, 1, 50)).Items.Select(i => i.PurchaseRequestID).OrderBy(i => i).ToArray();

    [Fact]
    public async Task An_employee_sees_only_their_own_requests_in_the_list_and_cannot_open_anyone_elses()
    {
        var (service, _) = Requests(Scopes.At(DataScopeLevel.Own, 5, new[] { 10 }));

        Assert.Equal(new[] { 1 }, await ListedIds(service));
        Assert.NotNull(await service.GetDetailAsync(1));
        Assert.Null(await service.GetDetailAsync(2));     // same department, not mine
        Assert.Null(await service.GetDetailAsync(3));
    }

    [Fact]
    public async Task A_department_manager_sees_the_requests_of_their_department_only()
    {
        var (service, _) = Requests(Scopes.At(DataScopeLevel.Department, 5, new[] { 10, 11 }));

        Assert.Equal(new[] { 1, 2 }, await ListedIds(service));
        Assert.NotNull(await service.GetDetailAsync(2));
        Assert.Null(await service.GetDetailAsync(3));
    }

    [Fact]
    public async Task Company_scope_sees_every_request()
    {
        var (service, _) = Requests(Scopes.WholeCompany(5));
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, await ListedIds(service));
    }

    [Fact]
    public async Task Procurement_sees_the_approved_requests_of_every_department_but_not_the_pending_ones()
    {
        var (service, _) = Requests(Scopes.At(DataScopeLevel.Department, 5, new[] { 10 }, "PO.Manage"));

        Assert.Equal(new[] { 1, 2, 4 }, await ListedIds(service));   // 4 is Approved in another department; 3 and 5 are not
        Assert.NotNull(await service.GetDetailAsync(4));
        Assert.Null(await service.GetDetailAsync(5));
    }

    [Fact]
    public async Task An_approver_always_sees_the_request_they_must_decide_whatever_their_scope()
    {
        var (service, uow) = Requests(Scopes.At(DataScopeLevel.Own, 5, new[] { 10 }));
        uow.Set<ApprovalRequest>().Add(new ApprovalRequest { ApprovalRequestID = 1, EntityType = "PurchaseRequest", EntityID = 5, RequestedBy = 9, Status = "PendingStep" });
        uow.Set<ApprovalStep>().Add(new ApprovalStep { ApprovalStepID = 1, ApprovalRequestID = 1, StepNumber = 1, AssignedTo = 5, Status = "PendingStep", IsRequired = true });

        Assert.Equal(new[] { 1, 5 }, await ListedIds(service));
        Assert.NotNull(await service.GetDetailAsync(5));
        Assert.Null(await service.GetDetailAsync(3));
    }
}

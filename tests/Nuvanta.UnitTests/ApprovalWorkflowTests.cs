using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

public class ApprovalWorkflowTests
{
    // users: 1 requester (manager 2), 2 department manager, 3 CFO, 4 CEO
    private const int Requester = 1, Manager = 2, Cfo = 3, Ceo = 4;
    private const int CfoRole = 30, CeoRole = 31;

    private static InMemoryUnitOfWork Seed(decimal unitPrice, out RecordingNotifications notes)
    {
        notes = new RecordingNotifications();
        var uow = new InMemoryUnitOfWork();
        uow.Set<Role>().AddRange(new[]
        {
            new Role { RoleID = CfoRole, CompanyID = 1, RoleName = "CFO", HierarchyLevel = 2 },
            new Role { RoleID = CeoRole, CompanyID = 1, RoleName = "CEO", HierarchyLevel = 1 },
        });
        uow.Set<User>().AddRange(new[]
        {
            new User { UserID = Requester, CompanyID = 1, ManagerUserID = Manager, FirstName = "R", LastName = "R", Email = "r@x.com", IsActive = true },
            new User { UserID = Manager, CompanyID = 1, FirstName = "M", LastName = "M", Email = "m@x.com", IsActive = true },
            new User { UserID = Cfo, CompanyID = 1, FirstName = "F", LastName = "F", Email = "f@x.com", IsActive = true },
            new User { UserID = Ceo, CompanyID = 1, FirstName = "C", LastName = "C", Email = "c@x.com", IsActive = true },
        });
        uow.Set<UserRole>().AddRange(new[]
        {
            new UserRole { UserID = Cfo, RoleID = CfoRole }, new UserRole { UserID = Ceo, RoleID = CeoRole },
        });
        uow.Set<Budget>().Add(new Budget { BudgetID = 1, CompanyID = 1, Status = "Approved", TotalAmount = 10_000_000m });
        uow.Set<BudgetAllocation>().Add(new BudgetAllocation { AllocationID = 1, BudgetID = 1, DepartmentID = 5, AllocatedAmount = 10_000_000m });
        uow.Set<Department>().Add(new Department { DepartmentID = 5, CompanyID = 1, DepartmentName = "IT" });
        uow.Set<PurchaseRequest>().Add(new PurchaseRequest { PurchaseRequestID = 1, CompanyID = 1, RequestedBy = Requester, DepartmentID = 5, BudgetID = 1, Status = "Draft", Justification = "j" });
        uow.Set<PurchaseRequestItem>().Add(new PurchaseRequestItem { RequestItemID = 1, PurchaseRequestID = 1, Quantity = 1, EstimatedUnitPrice = unitPrice });

        void Rule(int id, decimal min, decimal? max, params (int n, string type, int? role)[] steps)
        {
            uow.Set<ApprovalRule>().Add(new ApprovalRule { ApprovalRuleID = id, CompanyID = 1, EntityType = "PurchaseRequest", MinAmount = min, MaxAmount = max, Priority = id, IsActive = true, RuleName = "r" + id });
            foreach (var s in steps) uow.Set<ApprovalRuleStep>().Add(new ApprovalRuleStep { ApprovalRuleID = id, StepNumber = s.n, StepType = s.type, RequiredRoleID = s.role });
        }
        Rule(1, 0m, 50_000m, (1, "DirectManager", null));
        Rule(2, 50_000.0001m, 250_000m, (1, "DirectManager", null), (2, "Role", CfoRole));
        Rule(3, 250_000.0001m, null, (1, "DirectManager", null), (2, "Role", CfoRole), (3, "Role", CeoRole));
        return uow;
    }

    private static PurchaseRequestService Service(InMemoryUnitOfWork uow, int userId, RecordingNotifications notes)
        => new(uow, new FakeUser { UserId = userId, CompanyId = 1 }, notes, Scopes.WholeCompany(userId));

    [Theory]
    [InlineData(10_000, 1)]
    [InlineData(100_000, 2)]
    [InlineData(500_000, 3)]
    public async Task Submit_builds_the_approval_chain_for_the_amount(int amount, int expectedSteps)
    {
        var uow = Seed(amount, out var notes);
        var result = await Service(uow, Requester, notes).SubmitAsync(1, new SubmitPurchaseRequestDto(Requester));

        Assert.True(result.IsSuccess, result.Error);
        var steps = uow.Set<ApprovalStep>().OrderBy(s => s.StepNumber).ToList();
        Assert.Equal(expectedSteps, steps.Count);
        Assert.Equal(Manager, steps[0].AssignedTo);              // level 1 is the requester's direct manager
        if (expectedSteps > 1) Assert.Equal(CfoRole, steps[1].RequiredRoleID);
        if (expectedSteps > 2) Assert.Equal(CeoRole, steps[2].RequiredRoleID);
        Assert.Contains(notes.Sent, n => n.Type == "ApprovalRequested" && n.UserIds.Contains(Manager));
    }

    [Fact]
    public async Task Chain_must_be_approved_in_order_by_the_right_people_and_commits_budget_only_at_the_end()
    {
        var uow = Seed(100_000, out var notes);
        await Service(uow, Requester, notes).SubmitAsync(1, new SubmitPurchaseRequestDto(Requester));

        // the CFO cannot jump the queue: level 1 belongs to the direct manager
        var early = await Service(uow, Cfo, notes).ApproveAsync(1, new ApprovePurchaseRequestDto(Cfo, null));
        Assert.Equal("FORBIDDEN", early.ErrorCode);

        // the requester can never approve
        var self = await Service(uow, Requester, notes).ApproveAsync(1, new ApprovePurchaseRequestDto(Requester, null));
        Assert.Equal("MAKER_CANNOT_APPROVE", self.ErrorCode);

        var first = await Service(uow, Manager, notes).ApproveAsync(1, new ApprovePurchaseRequestDto(Manager, "ok"));
        Assert.True(first.IsSuccess, first.Error);
        Assert.Equal("PendingApproval", uow.Set<PurchaseRequest>().Single().Status);
        Assert.Empty(uow.Set<BudgetReservation>());
        Assert.Contains(notes.Sent, n => n.Type == "ApprovalRequested" && n.UserIds.Contains(Cfo));

        // the manager cannot approve a second level too
        var twice = await Service(uow, Manager, notes).ApproveAsync(1, new ApprovePurchaseRequestDto(Manager, null));
        Assert.False(twice.IsSuccess);

        var last = await Service(uow, Cfo, notes).ApproveAsync(1, new ApprovePurchaseRequestDto(Cfo, null));
        Assert.True(last.IsSuccess, last.Error);
        Assert.Equal("Approved", uow.Set<PurchaseRequest>().Single().Status);
        var reservation = Assert.Single(uow.Set<BudgetReservation>());
        Assert.Equal(100_000m, reservation.ReservedAmount);
        Assert.Contains(notes.Sent, n => n.Type == "PurchaseRequestApproved" && n.UserIds.Contains(Requester));
    }

    [Fact]
    public async Task A_requester_holding_a_chain_role_skips_that_level_instead_of_getting_stuck()
    {
        var uow = Seed(500_000, out var notes);
        uow.Set<UserRole>().Add(new UserRole { UserID = Requester, RoleID = CeoRole });
        uow.Set<User>().Single(u => u.UserID == Requester).ManagerUserID = null;

        var result = await Service(uow, Requester, notes).SubmitAsync(1, new SubmitPurchaseRequestDto(Requester));

        Assert.True(result.IsSuccess, result.Error);
        var step = Assert.Single(uow.Set<ApprovalStep>(), s => s.RequiredRoleID == CfoRole);
        Assert.Equal(1, step.StepNumber);
        Assert.DoesNotContain(uow.Set<ApprovalStep>(), s => s.RequiredRoleID == CeoRole);
    }

    // ---------- rule configuration ----------
    private static ApprovalRuleService Rules(InMemoryUnitOfWork uow) => new(uow, new FakeUser { UserId = Cfo, CompanyId = 1 });

    [Fact]
    public async Task Overlapping_active_rules_are_rejected()
    {
        var uow = Seed(1, out _);
        var overlapping = new UpsertApprovalRuleDto("x", "PurchaseRequest", 40_000m, 60_000m, 9, true,
            new[] { new ApprovalRuleStepInputDto(1, "DirectManager", null) });
        Assert.Equal("CONFLICT", (await Rules(uow).CreateAsync(overlapping)).ErrorCode);
    }

    [Fact]
    public async Task Rule_needs_numbered_steps_and_a_role_for_role_steps()
    {
        var uow = Seed(1, out _);
        uow.Set<ApprovalRule>().Clear();
        uow.Set<ApprovalRuleStep>().Clear();
        var rules = Rules(uow);

        Assert.Equal("VALIDATION", (await rules.CreateAsync(new UpsertApprovalRuleDto("x", "PurchaseRequest", 0m, 10m, 1, true,
            new[] { new ApprovalRuleStepInputDto(2, "DirectManager", null) }))).ErrorCode);          // gap in numbering
        Assert.Equal("VALIDATION", (await rules.CreateAsync(new UpsertApprovalRuleDto("x", "PurchaseRequest", 0m, 10m, 1, true,
            new[] { new ApprovalRuleStepInputDto(1, "Role", null) }))).ErrorCode);                   // role missing
        Assert.Equal("VALIDATION", (await rules.CreateAsync(new UpsertApprovalRuleDto("x", "PurchaseRequest", 10m, 5m, 1, true,
            new[] { new ApprovalRuleStepInputDto(1, "DirectManager", null) }))).ErrorCode);          // max < min

        var ok = await rules.CreateAsync(new UpsertApprovalRuleDto("ok", "PurchaseRequest", 0m, 10m, 1, true,
            new[] { new ApprovalRuleStepInputDto(1, "DirectManager", null), new ApprovalRuleStepInputDto(2, "Role", CfoRole) }));
        Assert.True(ok.IsSuccess, ok.Error);
        Assert.Equal("CFO", ok.Value!.Steps[1].RequiredRoleName);
    }
}

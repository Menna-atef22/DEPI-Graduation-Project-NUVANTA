using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Cancelling purchase requests and budgets, and releasing the budget commitment exactly once.</summary>
public class CancelTests
{
    private static (PurchaseRequestService Service, InMemoryUnitOfWork Uow) Requests(int userId = 5)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<BudgetAllocation>().Add(new BudgetAllocation { AllocationID = 1, BudgetID = 1, DepartmentID = 10, AllocatedAmount = 100000m });
        uow.Set<PurchaseRequest>().AddRange(new[]
        {
            Request(1, "Draft"), Request(2, "PendingApproval"), Request(3, "Approved"), Request(4, "Rejected"), Request(5, "Approved"), Request(6, "Approved"),
        });
        uow.Set<BudgetReservation>().AddRange(new[]
        {
            new BudgetReservation { ReservationID = 1, AllocationID = 1, PurchaseRequestID = 3, ReservedAmount = 40000m, Status = "Reserved" },
            new BudgetReservation { ReservationID = 2, AllocationID = 1, PurchaseRequestID = 5, ReservedAmount = 10000m, Status = "Reserved" },
            new BudgetReservation { ReservationID = 3, AllocationID = 1, PurchaseRequestID = 6, ReservedAmount = 5000m, Status = "Reserved" },
        });
        uow.Set<ApprovalRequest>().Add(new ApprovalRequest { ApprovalRequestID = 1, EntityType = "PurchaseRequest", EntityID = 2, RequestedBy = 5, Status = "Pending" });
        uow.Set<ApprovalStep>().AddRange(new[]
        {
            new ApprovalStep { ApprovalStepID = 1, ApprovalRequestID = 1, StepNumber = 1, AssignedTo = 8, Status = "Pending", IsRequired = true },
            new ApprovalStep { ApprovalStepID = 2, ApprovalRequestID = 1, StepNumber = 2, AssignedTo = 9, Status = "Pending", IsRequired = true },
        });
        uow.Set<PurchaseOrder>().AddRange(new[]
        {
            new PurchaseOrder { PurchaseOrderID = 1, CompanyID = 1, SupplierID = 1, PurchaseRequestID = 5, Status = "Issued" },     // active order on request 5
            new PurchaseOrder { PurchaseOrderID = 2, CompanyID = 1, SupplierID = 1, PurchaseRequestID = 6, Status = "Cancelled" },  // cancelled order on request 6
        });
        return (new PurchaseRequestService(uow, new FakeUser { UserId = userId, CompanyId = 1 }, new RecordingNotifications(), Scopes.WholeCompany(userId)), uow);
    }

    private static PurchaseRequest Request(int id, string status) => new()
    {
        PurchaseRequestID = id, CompanyID = 1, RequestedBy = 5, DepartmentID = 10, BudgetID = 1, Status = status, Justification = "x", RequestDate = DateTime.UtcNow
    };

    [Fact]
    public async Task Cancelling_an_approved_request_releases_its_commitment_once()
    {
        var (service, uow) = Requests();

        var cancelled = await service.CancelAsync(3, new CancelPurchaseRequestDto(5));

        Assert.True(cancelled.IsSuccess);
        Assert.Equal("Cancelled", cancelled.Value!.Request.Status);
        var reservation = uow.Set<BudgetReservation>().Single(r => r.PurchaseRequestID == 3);
        Assert.Equal("Released", reservation.Status);
        Assert.NotNull(reservation.ReleasedAt);
        Assert.NotNull(uow.Set<BudgetAllocation>().Single().LastCommitmentAt);   // the save is tied to the allocation's row version

        // a second cancel changes nothing (idempotent) and does not release twice
        var again = await service.CancelAsync(3, new CancelPurchaseRequestDto(5));
        Assert.True(again.IsSuccess);
        Assert.Equal(1, uow.Set<BudgetReservation>().Count(r => r.Status == "Released"));
    }

    [Fact]
    public async Task Cancelling_a_pending_request_closes_the_open_approval_so_nobody_is_asked_to_decide_it()
    {
        var (service, uow) = Requests();

        Assert.True((await service.CancelAsync(2, new CancelPurchaseRequestDto(5))).IsSuccess);

        Assert.Equal("Cancelled", uow.Set<ApprovalRequest>().Single().Status);
        Assert.All(uow.Set<ApprovalStep>(), s => Assert.Equal("Cancelled", s.Status));
        var inbox = await service.GetInboxAsync(8, 1, 20);
        Assert.Empty(inbox.Items);
    }

    [Fact]
    public async Task A_draft_can_be_cancelled_and_only_by_its_requester()
    {
        var (service, _) = Requests(userId: 5);
        Assert.True((await service.CancelAsync(1, new CancelPurchaseRequestDto(5))).IsSuccess);

        var (other, _) = Requests(userId: 6);
        Assert.Equal("FORBIDDEN", (await other.CancelAsync(1, new CancelPurchaseRequestDto(6))).ErrorCode);
    }

    [Fact]
    public async Task A_rejected_request_or_one_with_an_active_order_cannot_be_cancelled_and_a_cancelled_order_does_not_block()
    {
        var (service, uow) = Requests();

        Assert.Equal("INVALID_STATE", (await service.CancelAsync(4, new CancelPurchaseRequestDto(5))).ErrorCode);   // Rejected
        Assert.Equal("INVALID_STATE", (await service.CancelAsync(5, new CancelPurchaseRequestDto(5))).ErrorCode);   // active purchase order
        Assert.Equal("Reserved", uow.Set<BudgetReservation>().Single(r => r.PurchaseRequestID == 5).Status);       // nothing was released

        Assert.True((await service.CancelAsync(6, new CancelPurchaseRequestDto(5))).IsSuccess);                      // its only order is cancelled
        Assert.Equal("Released", uow.Set<BudgetReservation>().Single(r => r.PurchaseRequestID == 6).Status);
    }

    [Fact]
    public async Task Another_companys_request_looks_missing()
    {
        var (service, uow) = Requests();
        uow.Set<PurchaseRequest>().Single(r => r.PurchaseRequestID == 1).CompanyID = 2;
        Assert.Equal("NOT_FOUND", (await service.CancelAsync(1, new CancelPurchaseRequestDto(5))).ErrorCode);
    }

    // ---------- budgets ----------
    private static (BudgetService Service, InMemoryUnitOfWork Uow) Budgets(int userId)
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Budget>().AddRange(new[]
        {
            new Budget { BudgetID = 1, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "Draft", TotalAmount = 1m, CurrencyCode = "EGP", Status = "Draft", CreatedBy = 5 },
            new Budget { BudgetID = 2, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "Approved", TotalAmount = 1m, CurrencyCode = "EGP", Status = "Approved", CreatedBy = 5 },
            new Budget { BudgetID = 3, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "Rejected", TotalAmount = 1m, CurrencyCode = "EGP", Status = "Rejected", CreatedBy = 5 },
        });
        return (new BudgetService(uow, new FakeUser { UserId = userId, CompanyId = 1 }, Scopes.WholeCompany(userId)), uow);
    }

    [Fact]
    public async Task A_budget_that_was_never_approved_can_be_cancelled_by_its_creator_but_an_approved_one_is_locked()
    {
        var (service, _) = Budgets(5);

        Assert.Equal("Cancelled", (await service.CancelAsync(1)).Value!.Status);
        Assert.Equal("Cancelled", (await service.CancelAsync(3)).Value!.Status);
        Assert.Equal("INVALID_STATE", (await service.CancelAsync(2)).ErrorCode);
        Assert.True((await service.CancelAsync(1)).IsSuccess);   // idempotent
    }

    [Fact]
    public async Task Only_the_creator_can_cancel_a_budget()
    {
        var (service, uow) = Budgets(6);
        Assert.Equal("FORBIDDEN", (await service.CancelAsync(1)).ErrorCode);
        Assert.Equal("Draft", uow.Set<Budget>().Single(b => b.BudgetID == 1).Status);
    }
}

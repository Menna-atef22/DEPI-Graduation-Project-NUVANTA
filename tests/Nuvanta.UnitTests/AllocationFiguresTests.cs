using Nuvanta.Application.Interfaces;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>FR-BUD: Planned, Committed, Spent and Available for every allocation.</summary>
public class AllocationFiguresTests
{
    private static InMemoryUnitOfWork Seed()
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<Budget>().Add(new Budget { BudgetID = 1, CompanyID = 1, FinancialPeriodID = 1, BudgetName = "B", TotalAmount = 300000m, CurrencyCode = "EGP", Status = "Approved", CreatedBy = 1 });
        uow.Set<BudgetAllocation>().AddRange(new[]
        {
            new BudgetAllocation { AllocationID = 1, BudgetID = 1, DepartmentID = 5, AllocatedAmount = 100000m },
            new BudgetAllocation { AllocationID = 2, BudgetID = 1, DepartmentID = 6, AllocatedAmount = 50000m },   // nothing reserved
        });
        uow.Set<BudgetReservation>().AddRange(new[]
        {
            new BudgetReservation { ReservationID = 1, AllocationID = 1, PurchaseRequestID = 1, ReservedAmount = 40000m, Status = "Reserved" },
            new BudgetReservation { ReservationID = 2, AllocationID = 1, PurchaseRequestID = 2, ReservedAmount = 10000m, Status = "Reserved" },
            new BudgetReservation { ReservationID = 3, AllocationID = 1, PurchaseRequestID = 3, ReservedAmount = 99999m, Status = "Released" },   // cancelled: no longer counts
        });
        // request 1 was ordered, invoiced and 15,000 of it paid; a further 3,000 payment is still pending and must not count
        uow.Set<PurchaseOrder>().Add(new PurchaseOrder { PurchaseOrderID = 1, CompanyID = 1, SupplierID = 1, PurchaseRequestID = 1, Status = "Received" });
        uow.Set<SupplierInvoice>().Add(new SupplierInvoice { SupplierInvoiceID = 1, CompanyID = 1, SupplierID = 1, PurchaseOrderID = 1, InvoiceNumber = "I1", TotalAmount = 40000m, Status = "PartiallyPaid", CurrencyCode = "EGP" });
        uow.Set<Payment>().AddRange(new[]
        {
            new Payment { PaymentID = 1, CompanyID = 1, Amount = 15000m, Status = "Completed" },
            new Payment { PaymentID = 2, CompanyID = 1, Amount = 3000m, Status = "Pending" },
        });
        uow.Set<PaymentAllocation>().AddRange(new[]
        {
            new PaymentAllocation { PaymentAllocationID = 1, PaymentID = 1, SupplierInvoiceID = 1, AllocatedAmount = 15000m },
            new PaymentAllocation { PaymentAllocationID = 2, PaymentID = 2, SupplierInvoiceID = 1, AllocatedAmount = 3000m },
        });
        return uow;
    }

    [Fact]
    public async Task Each_allocation_shows_what_is_committed_spent_and_still_available()
    {
        var uow = Seed();
        var figures = await BudgetFigures.ForAllocationsAsync(uow, uow.Set<BudgetAllocation>(), default);

        var it = figures[1];
        Assert.Equal(100000m, it.Planned);
        Assert.Equal(35000m, it.Committed);     // request 1: 40,000 reserved - 15,000 paid = 25,000 ; request 2: 10,000
        Assert.Equal(15000m, it.Spent);         // the pending payment is not spent
        Assert.Equal(50000m, it.Available);     // 100,000 - 35,000 - 15,000

        var untouched = figures[2];
        Assert.Equal((50000m, 0m, 0m, 50000m), (untouched.Planned, untouched.Committed, untouched.Spent, untouched.Available));
    }

    [Fact]
    public async Task Paying_more_than_was_reserved_still_reduces_what_is_available()
    {
        var uow = Seed();
        uow.Set<PaymentAllocation>().Single(a => a.PaymentAllocationID == 1).AllocatedAmount = 45000m;   // invoice came in above the estimate

        var it = (await BudgetFigures.ForAllocationsAsync(uow, uow.Set<BudgetAllocation>(), default))[1];

        Assert.Equal(10000m, it.Committed);     // request 1 has nothing left to commit, request 2 still 10,000
        Assert.Equal(45000m, it.Spent);
        Assert.Equal(45000m, it.Available);
    }

    [Fact]
    public async Task The_budget_detail_carries_the_figures_of_every_allocation()
    {
        var uow = Seed();
        var service = new BudgetService(uow, new FakeUser { UserId = 1, CompanyId = 1 }, Scopes.WholeCompany(1));

        var detail = (await service.GetBudgetDetailsAsync(1))!;

        var it = detail.Allocations.Single(a => a.AllocationId == 1);
        Assert.Equal((100000m, 35000m, 15000m, 50000m), (it.AllocatedAmount, it.CommittedAmount, it.SpentAmount, it.AvailableAmount));
        Assert.Equal(50000m, detail.Allocations.Single(a => a.AllocationId == 2).AvailableAmount);
    }
}

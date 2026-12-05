using Nuvanta.Application.Common.Security;
using Nuvanta.Application.Services;
using Nuvanta.Domain.Entities;
using Nuvanta.UnitTests.TestSupport;

namespace Nuvanta.UnitTests;

/// <summary>Data scope on purchase orders, invoices, payments and receipts: they follow the request they came from.</summary>
public class RecordScopeTests
{
    // request 1: IT (dept 5), by user 5.   request 2: Finance (dept 6), by user 6.
    // order 10 <- request 1, order 11 <- request 2, order 12 has no request and was made by user 5.
    // invoice 20 <- order 10, invoice 21 <- order 11.   payment 30 pays invoice 20, payment 31 pays invoice 21.
    private static InMemoryUnitOfWork Data()
    {
        var uow = new InMemoryUnitOfWork();
        uow.Set<PurchaseRequest>().AddRange(new[]
        {
            new PurchaseRequest { PurchaseRequestID = 1, CompanyID = 1, DepartmentID = 5, RequestedBy = 5, Status = "Approved" },
            new PurchaseRequest { PurchaseRequestID = 2, CompanyID = 1, DepartmentID = 6, RequestedBy = 6, Status = "Approved" },
        });
        uow.Set<PurchaseOrder>().AddRange(new[]
        {
            new PurchaseOrder { PurchaseOrderID = 10, CompanyID = 1, SupplierID = 1, PurchaseRequestID = 1, CreatedBy = 50, Status = "Issued", CurrencyCode = "EGP" },
            new PurchaseOrder { PurchaseOrderID = 11, CompanyID = 1, SupplierID = 1, PurchaseRequestID = 2, CreatedBy = 50, Status = "Issued", CurrencyCode = "EGP" },
            new PurchaseOrder { PurchaseOrderID = 12, CompanyID = 1, SupplierID = 1, PurchaseRequestID = null, CreatedBy = 5, Status = "Draft", CurrencyCode = "EGP" },
        });
        uow.Set<SupplierInvoice>().AddRange(new[]
        {
            new SupplierInvoice { SupplierInvoiceID = 20, CompanyID = 1, SupplierID = 1, PurchaseOrderID = 10, InvoiceNumber = "A", CreatedBy = 60, Status = "Unpaid", CurrencyCode = "EGP" },
            new SupplierInvoice { SupplierInvoiceID = 21, CompanyID = 1, SupplierID = 1, PurchaseOrderID = 11, InvoiceNumber = "B", CreatedBy = 60, Status = "Unpaid", CurrencyCode = "EGP" },
        });
        uow.Set<Payment>().AddRange(new[]
        {
            new Payment { PaymentID = 30, CompanyID = 1, RecordedBy = 60, Status = "Pending", PaymentMethod = "Sandbox" },
            new Payment { PaymentID = 31, CompanyID = 1, RecordedBy = 60, Status = "Pending", PaymentMethod = "Sandbox" },
        });
        uow.Set<PaymentAllocation>().AddRange(new[]
        {
            new PaymentAllocation { PaymentAllocationID = 1, PaymentID = 30, SupplierInvoiceID = 20, AllocatedAmount = 1m },
            new PaymentAllocation { PaymentAllocationID = 2, PaymentID = 31, SupplierInvoiceID = 21, AllocatedAmount = 1m },
        });
        return uow;
    }

    private static RecordScope At(InMemoryUnitOfWork uow, DataScopeLevel level, int user, int[] departments)
        => new(uow, Scopes.At(level, user, departments));

    private static readonly string[] None = Array.Empty<string>();

    [Fact]
    public async Task A_department_user_sees_the_orders_invoices_and_payments_of_their_departments_requests_and_their_own_records()
    {
        var uow = Data();
        var scope = At(uow, DataScopeLevel.Department, 5, new[] { 5 });

        Assert.Equal(new[] { 10, 12 }, (await scope.VisibleOrderIdsAsync(1, None))!.OrderBy(i => i));   // 12: made by them, no request
        Assert.Equal(new[] { 20 }, await scope.VisibleInvoiceIdsAsync(1, None));
        Assert.Equal(new[] { 30 }, await scope.VisiblePaymentIdsAsync(1, None));
    }

    [Fact]
    public async Task An_own_scope_user_sees_only_what_they_created_or_requested()
    {
        var uow = Data();
        var scope = At(uow, DataScopeLevel.Own, 5, new[] { 5 });

        Assert.Equal(new[] { 10, 12 }, (await scope.VisibleOrderIdsAsync(1, None))!.OrderBy(i => i));   // request 1 is theirs
        var other = At(uow, DataScopeLevel.Own, 77, new[] { 5 });
        Assert.Empty((await other.VisibleOrderIdsAsync(1, None))!);
        Assert.Empty((await other.VisibleInvoiceIdsAsync(1, None))!);
        Assert.Empty((await other.VisiblePaymentIdsAsync(1, None))!);
    }

    [Fact]
    public async Task Whole_company_scope_and_holders_of_the_function_permission_are_not_restricted()
    {
        var uow = Data();
        Assert.Null(await At(uow, DataScopeLevel.Company, 1, new[] { 5 }).VisibleOrderIdsAsync(1, None));
        Assert.Null(await At(uow, DataScopeLevel.All, 1, Array.Empty<int>()).VisiblePaymentIdsAsync(1, None));

        var procurement = new RecordScope(uow, Scopes.At(DataScopeLevel.Department, 9, new[] { 9 }, "PO.Manage"));
        Assert.Null(await procurement.VisibleOrderIdsAsync(1, new[] { "PO.Manage" }));
        Assert.Empty((await procurement.VisibleOrderIdsAsync(1, None))!);                                   // the same user without the exemption sees nothing
    }

    [Fact]
    public async Task The_order_list_and_detail_hide_other_departments_orders_and_show_the_rest_in_full_to_procurement()
    {
        var uow = Data();
        uow.Set<Supplier>().Add(new Supplier { SupplierID = 1, CompanyID = 1, SupplierName = "S", Status = "Active" });
        var user = new FakeUser { UserId = 5, CompanyId = 1 };

        var restricted = new PurchaseOrderService(uow, user, new RecordingNotifications(), At(uow, DataScopeLevel.Department, 5, new[] { 5 }));
        var list = await restricted.GetPagedAsync(1, null, null, null, null, null, 1, 50);
        Assert.Equal(new[] { 10, 12 }, list.Items.Select(o => o.PurchaseOrderID).OrderBy(i => i));
        Assert.NotNull(await restricted.GetDetailAsync(10));
        Assert.Null(await restricted.GetDetailAsync(11));

        var procurement = new PurchaseOrderService(uow, user, new RecordingNotifications(),
            new RecordScope(uow, Scopes.At(DataScopeLevel.Department, 9, new[] { 9 }, "PO.Manage")));
        Assert.Equal(3, (await procurement.GetPagedAsync(1, null, null, null, null, null, 1, 50)).TotalCount);
        Assert.NotNull(await procurement.GetDetailAsync(11));
    }
}

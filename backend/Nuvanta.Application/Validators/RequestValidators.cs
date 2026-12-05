using FluentValidation;
using Nuvanta.Application.DTOs;

namespace Nuvanta.Application.Validators;

// Shape checks only (required, positive, length). Business rules (state, scope, balances) stay in the services.
// Identity fields (companyId, userId, createdBy...) are filled from the JWT, so they are never validated here.

public class CreatedBudgetDtoValidator : AbstractValidator<CreatedBudgetDto>
{
    public CreatedBudgetDtoValidator()
    {
        RuleFor(x => x.FinancialPeriodID).GreaterThan(0);
        RuleFor(x => x.BudgetName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TotalAmount).GreaterThan(0);
        RuleFor(x => x.OpeningCash).GreaterThanOrEqualTo(0);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
    }
}

public class UpdateBudgetDtoValidator : AbstractValidator<UpdateBudgetDto>
{
    public UpdateBudgetDtoValidator()
    {
        RuleFor(x => x.BudgetName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.TotalAmount).GreaterThan(0);
        RuleFor(x => x.OpeningCash).GreaterThanOrEqualTo(0).When(x => x.OpeningCash.HasValue);
        RuleFor(x => x.CurrencyCode).NotEmpty().Length(3);
    }
}

public class UpsertAllocationsDtoValidator : AbstractValidator<UpsertAllocationsDto>
{
    public UpsertAllocationsDtoValidator()
    {
        RuleFor(x => x.Allocations).NotEmpty();
        RuleForEach(x => x.Allocations).ChildRules(a =>
        {
            a.RuleFor(i => i.AllocatedAmount).GreaterThan(0);
            a.RuleFor(i => i).Must(i => i.DepartmentId is not null || i.CostCenterId is not null || i.CategoryId is not null)
                .WithMessage("An allocation needs a department, cost center or category.");
        });
    }
}

public class RejectBudgetDtoValidator : AbstractValidator<RejectBudgetDto>
{
    public RejectBudgetDtoValidator() => RuleFor(x => x.Reson).NotEmpty().MaximumLength(1000);
}

public class CreateDepartmentDtoValidator : AbstractValidator<CreateDepartmentDto>
{
    public CreateDepartmentDtoValidator() => RuleFor(x => x.DepartmentName).NotEmpty().MaximumLength(150);
}

public class CreateSupplierDtoValidator : AbstractValidator<CreateSupplierDto>
{
    public CreateSupplierDtoValidator()
    {
        RuleFor(x => x.SupplierName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Email).EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email));
    }
}

public class CreatePurchaseRequestDtoValidator : AbstractValidator<CreatePurchaseRequestDto>
{
    public CreatePurchaseRequestDtoValidator()
    {
        RuleFor(x => x.DepartmentID).GreaterThan(0);
        RuleFor(x => x.BudgetID).GreaterThan(0);
        RuleFor(x => x.Justification).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.Items).NotEmpty();
        RuleForEach(x => x.Items).ChildRules(i =>
        {
            i.RuleFor(p => p.ItemDescription).NotEmpty();
            i.RuleFor(p => p.Quantity).GreaterThan(0);
            i.RuleFor(p => p.EstimatedUnitPrice).GreaterThanOrEqualTo(0);
        });
    }
}

public class RejectPurchaseRequestDtoValidator : AbstractValidator<RejectPurchaseRequestDto>
{
    public RejectPurchaseRequestDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public class ReturnPurchaseRequestDtoValidator : AbstractValidator<ReturnPurchaseRequestDto>
{
    public ReturnPurchaseRequestDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public class CreatePurchaseOrderDtoValidator : AbstractValidator<CreatePurchaseOrderDto>
{
    public CreatePurchaseOrderDtoValidator()
    {
        RuleFor(x => x.PurchaseRequestID).GreaterThan(0);
        RuleFor(x => x.SupplierID).GreaterThan(0);
    }
}

public class CreateGoodsReceiptDtoValidator : AbstractValidator<CreateGoodsReceiptDto>
{
    public CreateGoodsReceiptDtoValidator()
    {
        RuleFor(x => x.PurchaseOrderID).GreaterThan(0);
        RuleFor(x => x.WarehouseID).GreaterThan(0);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(p => p.ReceivedQuantity).GreaterThan(0);
            l.RuleFor(p => p.AcceptedQuantity).GreaterThanOrEqualTo(0);
            l.RuleFor(p => p.RejectedQuantity).GreaterThanOrEqualTo(0);
        });
    }
}

public class CreateSupplierInvoiceDtoValidator : AbstractValidator<CreateSupplierInvoiceDto>
{
    public CreateSupplierInvoiceDtoValidator()
    {
        RuleFor(x => x.PurchaseOrderID).GreaterThan(0);
        RuleFor(x => x.InvoiceNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Lines).NotEmpty();
        RuleForEach(x => x.Lines).ChildRules(l =>
        {
            l.RuleFor(p => p.PurchaseOrderItemID).GreaterThan(0);
            l.RuleFor(p => p.Quantity).GreaterThan(0);
            l.RuleFor(p => p.UnitPrice).GreaterThanOrEqualTo(0);
            l.RuleFor(p => p.TaxAmount).GreaterThanOrEqualTo(0);
            l.RuleFor(p => p.DiscountAmount).GreaterThanOrEqualTo(0);
        });
    }
}

public class CreatePaymentDtoValidator : AbstractValidator<CreatePaymentDto>
{
    public CreatePaymentDtoValidator()
    {
        RuleFor(x => x.SupplierID).GreaterThan(0);
        RuleFor(x => x.PaymentMethod).NotEmpty();
        RuleFor(x => x.PaymentReference).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Allocations).NotEmpty();
        RuleForEach(x => x.Allocations).ChildRules(a =>
        {
            a.RuleFor(p => p.SupplierInvoiceID).GreaterThan(0);
            a.RuleFor(p => p.Amount).GreaterThan(0);
        });
    }
}

public class ConfirmPaymentDtoValidator : AbstractValidator<ConfirmPaymentDto>
{
    public ConfirmPaymentDtoValidator()
    {
        RuleFor(x => x.CashAccountID).GreaterThan(0);
        RuleFor(x => x.TransactionReference).MaximumLength(150);
        RuleFor(x => x.ProviderTransactionID).MaximumLength(150);
    }
}

public class FailPaymentDtoValidator : AbstractValidator<FailPaymentDto>
{
    public FailPaymentDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(1000);
}

public class ReverseJournalEntryDtoValidator : AbstractValidator<ReverseJournalEntryDto>
{
    public ReverseJournalEntryDtoValidator() => RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
}

public class CreateCashTransactionDtoValidator : AbstractValidator<CreateCashTransactionDto>
{
    public CreateCashTransactionDtoValidator()
    {
        RuleFor(x => x.CashAccountID).GreaterThan(0);
        RuleFor(x => x.CounterAccountID).GreaterThan(0);
        RuleFor(x => x.TransactionType).Must(t => t is "Incoming" or "Outgoing").WithMessage("TransactionType must be Incoming or Outgoing.");
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.ReferenceNumber).MaximumLength(100);
    }
}

public class UpsertApprovalRuleDtoValidator : AbstractValidator<UpsertApprovalRuleDto>
{
    public UpsertApprovalRuleDtoValidator()
    {
        RuleFor(x => x.RuleName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.EntityType).NotEmpty();
        RuleFor(x => x.MinAmount).GreaterThanOrEqualTo(0);
        RuleFor(x => x.MaxAmount!.Value).GreaterThan(x => x.MinAmount).When(x => x.MaxAmount.HasValue);
        RuleFor(x => x.Steps).NotEmpty();
    }
}

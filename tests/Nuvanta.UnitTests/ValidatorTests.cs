using Nuvanta.Application.DTOs;
using Nuvanta.Application.Validators;

namespace Nuvanta.UnitTests;

public class ValidatorTests
{
    [Fact]
    public void Payment_needs_reference_and_positive_allocations()
    {
        var result = new CreatePaymentDtoValidator().Validate(new CreatePaymentDto(1, "Sandbox", null, "",
            null, new[] { new PaymentAllocationInputDto(1, 0m) }));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == "PaymentReference");
        Assert.Contains(result.Errors, e => e.PropertyName == "Allocations[0].Amount");
    }

    [Fact]
    public void Valid_payment_passes() =>
        Assert.True(new CreatePaymentDtoValidator().Validate(new CreatePaymentDto(1, "Sandbox", null, "PAY-1",
            null, new[] { new PaymentAllocationInputDto(1, 10m) })).IsValid);

    [Fact]
    public void Purchase_request_items_are_validated_per_line()
    {
        var dto = new CreatePurchaseRequestDto(0, 0, 5, 1, null, "why",
            new[] { new PurchaseRequestItemInputDto(null, "Monitor", 0m, 10m) });
        var result = new CreatePurchaseRequestDtoValidator().Validate(dto);

        Assert.Contains(result.Errors, e => e.PropertyName == "Items[0].Quantity");
    }

    [Fact]
    public void Budget_amount_and_currency_are_checked()
    {
        var result = new CreatedBudgetDtoValidator().Validate(new CreatedBudgetDto(0, 1, "B", 0m, "EGPP", 0));
        Assert.Contains(result.Errors, e => e.PropertyName == "TotalAmount");
        Assert.Contains(result.Errors, e => e.PropertyName == "CurrencyCode");
    }

    [Fact]
    public void Cash_transaction_type_must_be_incoming_or_outgoing() =>
        Assert.False(new CreateCashTransactionDtoValidator().Validate(
            new CreateCashTransactionDto(1, "Sideways", 5m, 2, null, null, null)).IsValid);
}

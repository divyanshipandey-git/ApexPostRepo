using ApexPost.Application.Services.Transactions;
using ApexPost.Domain.Entities;
using ApexPost.Domain.ValueObjects;

using Xunit;

namespace ApexPost.UnitTests.Application;

/// <summary>
/// Characterization tests for the request limits. They were written against the original single-expression
/// implementation (cyclomatic complexity 28) and must stay green after it was split into small rules.
/// </summary>
public class CounterSaleRequestValidatorTests
{
    private static CounterSaleProductRequest Line(string sku = "SKU-1", int qty = 1) => new(sku, qty);
    private static readonly Dimensions Box = new(10, 10, 10);

    private static CounterSaleRequest Request(
        string counterId = "COUNTER-1",
        IReadOnlyCollection<CounterSaleProductRequest>? products = null,
        PaymentMethod payment = PaymentMethod.Cash,
        CounterShippingRequest? shipping = null,
        CounterMoneyOrderRequest? moneyOrder = null)
        => new(counterId, products ?? [Line()], payment, shipping, moneyOrder);

    private static CounterShippingRequest Ship(string itemType = "Parcel", string zone = "ZONE-1")
        => new(itemType, 1m, Box, zone, ShippingServiceLevel.Standard);

    private static CounterMoneyOrderRequest Order(decimal amount = 10m, string sender = "Sender", string recipient = "Recipient",
        CounterIdentityVerificationRequest? id = null) => new(amount, sender, recipient, id);

    private static CounterIdentityVerificationRequest Identity(string type = "Passport", string masked = "XXXX1234")
        => new(type, masked, true);

    [Fact] public void A_plain_product_sale_is_valid() => CounterSaleRequestValidator.IsValid(Request()).Should().BeTrue();

    [Theory]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("C", true)]
    public void CounterId_must_have_text(string id, bool expected) => CounterSaleRequestValidator.IsValid(Request(counterId: id)).Should().Be(expected);

    [Theory]
    [InlineData(128, true)]
    [InlineData(129, false)]
    public void CounterId_length_limit(int length, bool expected) =>
        CounterSaleRequestValidator.IsValid(Request(counterId: new string('c', length))).Should().Be(expected);

    [Theory]
    [InlineData(50, true)]
    [InlineData(51, false)]
    public void Product_count_limit(int count, bool expected) =>
        CounterSaleRequestValidator.IsValid(Request(products: Enumerable.Range(0, count).Select(i => Line($"S{i}")).ToArray())).Should().Be(expected);

    [Fact] public void Empty_sale_with_nothing_else_is_invalid() => CounterSaleRequestValidator.IsValid(Request(products: [])).Should().BeFalse();
    [Fact] public void No_products_is_fine_when_shipping_is_present() => CounterSaleRequestValidator.IsValid(Request(products: [], shipping: Ship())).Should().BeTrue();
    [Fact] public void No_products_is_fine_when_a_money_order_is_present() => CounterSaleRequestValidator.IsValid(Request(products: [], moneyOrder: Order())).Should().BeTrue();
    [Fact] public void Null_product_list_is_invalid() => CounterSaleRequestValidator.IsValid(Request() with { Products = null! }).Should().BeFalse();
    [Fact] public void Null_product_line_is_invalid() => CounterSaleRequestValidator.IsValid(Request(products: [null!])).Should().BeFalse();

    [Theory]
    [InlineData("", 1, false)]
    [InlineData("  ", 1, false)]
    [InlineData("12345678901234567890", 1, true)]
    [InlineData("123456789012345678901", 1, false)]
    [InlineData("SKU", 0, false)]
    [InlineData("SKU", 1, true)]
    [InlineData("SKU", 1000, true)]
    [InlineData("SKU", 1001, false)]
    [InlineData("SKU", -1, false)]
    public void Product_line_limits(string sku, int qty, bool expected) =>
        CounterSaleRequestValidator.IsValid(Request(products: [Line(sku, qty)])).Should().Be(expected);

    [Fact] public void Undefined_payment_method_is_invalid() => CounterSaleRequestValidator.IsValid(Request(payment: (PaymentMethod)99)).Should().BeFalse();

    [Theory]
    [InlineData("Parcel", "Z", true)]
    [InlineData("", "Z", false)]
    [InlineData("P", "", false)]
    [InlineData("1234567890123456", "Z", true)]
    [InlineData("12345678901234567", "Z", false)]
    [InlineData("P", "12345678901234567890123456789012", true)]
    [InlineData("P", "123456789012345678901234567890123", false)]
    public void Shipping_limits(string itemType, string zone, bool expected) =>
        CounterSaleRequestValidator.IsValid(Request(shipping: Ship(itemType, zone))).Should().Be(expected);

    [Theory]
    [InlineData(0, "S", "R", false)]
    [InlineData(-1, "S", "R", false)]
    [InlineData(1_000_000_000, "S", "R", true)]
    [InlineData(1_000_000_001, "S", "R", false)]
    [InlineData(5, "", "R", false)]
    [InlineData(5, "S", "", false)]
    public void Money_order_limits(decimal amount, string sender, string recipient, bool expected) =>
        CounterSaleRequestValidator.IsValid(Request(moneyOrder: Order(amount, sender, recipient))).Should().Be(expected);

    [Theory]
    [InlineData(120, 120, true)]
    [InlineData(121, 1, false)]
    [InlineData(1, 121, false)]
    public void Money_order_name_lengths(int senderLen, int recipientLen, bool expected) =>
        CounterSaleRequestValidator.IsValid(Request(moneyOrder: Order(5, new string('s', senderLen), new string('r', recipientLen)))).Should().Be(expected);

    [Theory]
    [InlineData("Passport", "XXXX1234", true)]
    [InlineData("", "XXXX1234", false)]
    [InlineData("Passport", "", false)]
    [InlineData("Passport", "123456789012345678901234567890123", false)]
    [InlineData("Passport", "12345678901234567890123456789012", true)]
    public void Identity_limits(string type, string masked, bool expected) =>
        CounterSaleRequestValidator.IsValid(Request(moneyOrder: Order(id: Identity(type, masked)))).Should().Be(expected);

    [Fact] public void Identity_document_type_length_limit() =>
        CounterSaleRequestValidator.IsValid(Request(moneyOrder: Order(id: Identity(new string('t', 81))))).Should().BeFalse();
    [Fact] public void Identity_document_type_at_limit() =>
        CounterSaleRequestValidator.IsValid(Request(moneyOrder: Order(id: Identity(new string('t', 80))))).Should().BeTrue();
}

/// <summary>Minimal assertion shim so this file reads like the other tests without adding a package.</summary>
internal static class BoolShim
{
    public static BoolAssert Should(this bool actual) => new(actual);
}

internal readonly struct BoolAssert(bool actual)
{
    public void BeTrue() => Assert.True(actual);
    public void BeFalse() => Assert.False(actual);
    public void Be(bool expected) => Assert.Equal(expected, actual);
}

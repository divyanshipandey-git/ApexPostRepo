namespace ApexPost.Application.Services.Transactions;

/// <summary>Structural limits of a counter sale request (lengths, counts, ranges) that attribute validation does not cover.</summary>
public static class CounterSaleRequestValidator
{
    private const int MaxCounterIdLength = 128;
    private const int MaxProducts = 50;
    private const int MaxSkuLength = 20;
    private const int MaxQuantity = 1000;
    private const int MaxItemTypeLength = 16;
    private const int MaxZoneLength = 32;
    private const decimal MaxMoneyOrderAmount = 1_000_000_000m;
    private const int MaxPartyNameLength = 120;
    private const int MaxDocumentTypeLength = 80;
    private const int MaxMaskedNumberLength = 32;

    public static bool IsValid(CounterSaleRequest request) =>
        HasBoundedText(request.CounterId, MaxCounterIdLength) &&
        AreProductsValid(request) &&
        Enum.IsDefined(request.PaymentMethod) &&
        IsShippingValid(request.Shipping) &&
        IsMoneyOrderValid(request.MoneyOrder);

    private static bool AreProductsValid(CounterSaleRequest request) =>
        request.Products is { Count: <= MaxProducts } products &&
        (products.Count > 0 || request.Shipping is not null || request.MoneyOrder is not null) &&
        products.All(IsProductLineValid);

    private static bool IsProductLineValid(CounterSaleProductRequest? line) =>
        line is not null &&
        HasBoundedText(line.Sku, MaxSkuLength) &&
        line.Quantity is > 0 and <= MaxQuantity;

    private static bool IsShippingValid(CounterShippingRequest? shipping) =>
        shipping is null ||
        (HasBoundedText(shipping.ItemType, MaxItemTypeLength) &&
         HasBoundedText(shipping.DestinationZone, MaxZoneLength));

    private static bool IsMoneyOrderValid(CounterMoneyOrderRequest? order) =>
        order is null ||
        (order.Amount is > 0 and <= MaxMoneyOrderAmount &&
         HasBoundedText(order.SenderName, MaxPartyNameLength) &&
         HasBoundedText(order.RecipientName, MaxPartyNameLength) &&
         IsIdentityValid(order.IdentityVerification));

    private static bool IsIdentityValid(CounterIdentityVerificationRequest? identity) =>
        identity is null ||
        (HasBoundedText(identity.DocumentType, MaxDocumentTypeLength) &&
         HasBoundedText(identity.MaskedDocumentNumber, MaxMaskedNumberLength));

    /// <summary>The text has content and is at most <paramref name="maxLength"/> characters.</summary>
    private static bool HasBoundedText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength;
}

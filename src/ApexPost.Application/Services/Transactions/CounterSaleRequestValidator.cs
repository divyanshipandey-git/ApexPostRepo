namespace ApexPost.Application.Services.Transactions;

/// <summary>Structural limits of a counter sale request (lengths, counts, ranges) that attribute validation does not cover.</summary>
public static class CounterSaleRequestValidator
{
    public static bool IsValid(CounterSaleRequest request) =>
        !string.IsNullOrWhiteSpace(request.CounterId) &&
        request.CounterId.Length <= 128 &&
        request.Products is { Count: <= 50 } &&
        (request.Products.Count > 0 || request.Shipping is not null || request.MoneyOrder is not null) &&
        request.Products.All(line => line is not null &&
            !string.IsNullOrWhiteSpace(line.Sku) &&
            line.Sku.Length <= 20 &&
            line.Quantity is > 0 and <= 1000) &&
        Enum.IsDefined(request.PaymentMethod) &&
        (request.Shipping is null ||
         (!string.IsNullOrWhiteSpace(request.Shipping.ItemType) &&
           request.Shipping.ItemType.Length <= 16 &&
           !string.IsNullOrWhiteSpace(request.Shipping.DestinationZone) &&
           request.Shipping.DestinationZone.Length <= 32)) &&
        (request.MoneyOrder is null ||
         (request.MoneyOrder.Amount > 0 &&
           request.MoneyOrder.Amount <= 1_000_000_000m &&
           !string.IsNullOrWhiteSpace(request.MoneyOrder.SenderName) &&
           request.MoneyOrder.SenderName.Length <= 120 &&
           !string.IsNullOrWhiteSpace(request.MoneyOrder.RecipientName) &&
           request.MoneyOrder.RecipientName.Length <= 120 &&
           (request.MoneyOrder.IdentityVerification is null ||
            (!string.IsNullOrWhiteSpace(request.MoneyOrder.IdentityVerification.DocumentType) &&
             request.MoneyOrder.IdentityVerification.DocumentType.Length <= 80 &&
             !string.IsNullOrWhiteSpace(request.MoneyOrder.IdentityVerification.MaskedDocumentNumber) &&
             request.MoneyOrder.IdentityVerification.MaskedDocumentNumber.Length <= 32))));
}

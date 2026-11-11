namespace AppsFlyer.Maui;

public sealed class PurchaseDetails
{
    public required string ProductId { get; init; }

    /// <summary>
    /// <c>subscription</c>, <c>one_time_purchase</c> / <c>oneTimePurchase</c>.
    /// </summary>
    public required string PurchaseType { get; init; }

    /// <summary>Android purchase token.</summary>
    public string? PurchaseToken { get; init; }

    /// <summary>iOS StoreKit transaction id.</summary>
    public string? TransactionId { get; init; }
}

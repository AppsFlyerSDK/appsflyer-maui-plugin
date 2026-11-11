namespace AppsFlyer.Maui;

public sealed class InviteLinkOptions
{
    public string? Channel { get; init; }

    public string? Campaign { get; init; }

    public string? ReferrerName { get; init; }

    public string? ReferrerImageUrl { get; init; }

    /// <summary>Customer / referrer id. Mapped to publicApi <c>parameters.referrerCustomerId</c>; resolver remaps per platform.</summary>
    public string? CustomerId { get; init; }

    public string? BaseDeepLink { get; init; }

    public string? BrandDomain { get; init; }

    public IReadOnlyDictionary<string, string>? UserParams { get; init; }
}

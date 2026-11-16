using System.Text.Json;

namespace AppsFlyer.Maui;

public sealed class ConsentData(
    bool isUserSubjectToGdpr,
    bool? hasConsentForDataUsage = null,
    bool? hasConsentForAdsPersonalization = null,
    bool? hasConsentForAdStorage = null)
{
    public bool IsUserSubjectToGdpr { get; } = isUserSubjectToGdpr;
    public bool? HasConsentForDataUsage { get; } = hasConsentForDataUsage;
    public bool? HasConsentForAdsPersonalization { get; } = hasConsentForAdsPersonalization;
    public bool? HasConsentForAdStorage { get; } = hasConsentForAdStorage;
}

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

/// <summary>
/// Single exception type for RPC failures (D12). Check <see cref="Kind"/> and <see cref="Code"/>.
/// </summary>
public sealed class AppsFlyerException(
    AppsFlyerExceptionKind kind,
    int? code,
    string message,
    Exception? innerException = null)
    : Exception(message, innerException)
{
    public AppsFlyerExceptionKind Kind { get; } = kind;

    public int? Code { get; } = code;
}

public enum AppsFlyerExceptionKind
{
    Protocol,
    Sdk,
}

public sealed class ConversionDataEventArgs(IReadOnlyDictionary<string, JsonElement> data) : EventArgs
{
    public IReadOnlyDictionary<string, JsonElement> Data { get; } = data ?? throw new ArgumentNullException(nameof(data));
}

public sealed class ConversionDataFailedEventArgs(string? error, string? message, int? code) : EventArgs
{
    public string? Error { get; } = error;

    public string? Message { get; } = message;

    public int? Code { get; } = code;
}

public sealed class DeepLinkEventArgs(DeepLink deepLink) : EventArgs
{
    public DeepLink DeepLink { get; } = deepLink ?? throw new ArgumentNullException(nameof(deepLink));
}

public sealed class SessionReadyEventArgs : EventArgs;

public enum DeepLinkStatus
{
    Found,
    NotFound,
    Failure,
}

/// <summary>
/// Unified deep-link payload. Android may send <c>deepLink</c> as a JSON string; iOS as an object.
/// </summary>
public sealed class DeepLink
{
    public DeepLinkStatus Status { get; init; }

    public string? Error { get; init; }

    /// <summary>
    /// Click / attribution parameters from the nested <c>deepLink</c> object (when present).
    /// </summary>
    public IReadOnlyDictionary<string, JsonElement>? ClickEvent { get; init; }

    internal static DeepLink ParseEventData(JsonElement data)
    {
        // TryGetProperty throws on non-object (incl. default/Undefined from a missing "data").
        if (data.ValueKind != JsonValueKind.Object)
            return new DeepLink { Status = DeepLinkStatus.Failure };

        return new DeepLink
        {
            Status = ParseStatus(TryGetString(data, "status")),
            Error = TryGetString(data, "error"),
            ClickEvent = TryParseClickEvent(data),
        };
    }

    // al: accept both SDK7 camelCase (iOS) and UPPER (legacy / Android variants)
    private static DeepLinkStatus ParseStatus(string? raw) => raw?.ToLowerInvariant() switch
    {
        "found" => DeepLinkStatus.Found,
        "notfound" or "not_found" => DeepLinkStatus.NotFound,
        _ => DeepLinkStatus.Failure,
    };

    private static IReadOnlyDictionary<string, JsonElement>? TryParseClickEvent(JsonElement data)
    {
        if (!data.TryGetProperty("deepLink", out var deepLink) &&
            !data.TryGetProperty("clickEvent", out deepLink))
        {
            return null;
        }

        JsonElement obj = deepLink.ValueKind switch
        {
            JsonValueKind.Object => deepLink,
            JsonValueKind.String => ParseObjectString(deepLink.GetString()!),
            _ => default,
        };

        if (obj.ValueKind != JsonValueKind.Object)
            return null;

        var map = ToDictionary(obj);

        // Some wires put is_deferred next to deepLink rather than inside it.
        if (!map.ContainsKey("is_deferred") && data.TryGetProperty("is_deferred", out var deferred))
            map["is_deferred"] = deferred.Clone();

        return map;
    }

    private static Dictionary<string, JsonElement> ToDictionary(JsonElement element)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
                map[prop.Name] = prop.Value.Clone();
        }

        return map;
    }

    private static JsonElement ParseObjectString(string json)
    {
        try
        {
            return JsonElement.Parse(json);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static string? TryGetString(JsonElement data, string name)
    {
        if (!data.TryGetProperty(name, out var value))
            return null;

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => value.ToString(),
        };
    }
}

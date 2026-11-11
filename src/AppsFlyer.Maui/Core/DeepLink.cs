using System.Text.Json;
using AppsFlyer.Maui.Core;

namespace AppsFlyer.Maui;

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

    public static DeepLink ParseEventData(JsonElement data)
    {
        var status = ParseStatus(TryGetString(data, "status"));
        var error = TryGetString(data, "error");
        var click = TryParseClickEvent(data);

        return new DeepLink
        {
            Status = status,
            Error = error,
            ClickEvent = click,
        };
    }

    private static DeepLinkStatus ParseStatus(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
            return DeepLinkStatus.Failure;

        // al: accept both SDK7 camelCase (iOS) and UPPER (legacy / Android variants)
        return raw.ToLowerInvariant() switch
        {
            "found" => DeepLinkStatus.Found,
            "notfound" or "not_found" => DeepLinkStatus.NotFound,
            "failure" or "error" => DeepLinkStatus.Failure,
            _ => DeepLinkStatus.Failure,
        };
    }

    private static IReadOnlyDictionary<string, JsonElement>? TryParseClickEvent(JsonElement data)
    {
        if (!data.TryGetProperty("deepLink", out var deepLink) &&
            !data.TryGetProperty("clickEvent", out deepLink))
            return null;

        JsonElement obj = deepLink.ValueKind switch
        {
            JsonValueKind.Object => deepLink,
            JsonValueKind.String => ParseObjectString(deepLink.GetString()),
            _ => default,
        };

        if (obj.ValueKind != JsonValueKind.Object)
            return null;

        var map = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var prop in obj.EnumerateObject())
            map[prop.Name] = prop.Value.Clone();

        // Some wires put is_deferred next to deepLink rather than inside it.
        if (!map.ContainsKey("is_deferred") && data.TryGetProperty("is_deferred", out var deferred))
            map["is_deferred"] = deferred.Clone();

        return map;
    }

    private static JsonElement ParseObjectString(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return default;

        try
        {
            return JsonSerializer.Deserialize(json, RpcJsonContext.Default.JsonElement);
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

        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }
}

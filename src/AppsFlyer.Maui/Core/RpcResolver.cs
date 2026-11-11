using System.Text.Json;
using System.Text.Json.Nodes;
using AppsFlyer.Maui.Generated;

namespace AppsFlyer.Maui.Core;

/// <summary>
/// Ports js-core <c>applyMappings</c>/<c>resolveRpc</c>: publicApi params → platform wire params.
/// </summary>
internal static class RpcResolver
{
    // al: named transforms that change values; missing/identity schema names fall through to `return value`
    private static readonly Dictionary<string, Func<JsonNode?, JsonNode?>> Transforms =
        new(StringComparer.Ordinal)
        {
            ["androidLogLevel"] = AndroidLogLevel,
            ["androidPurchaseType"] = AndroidPurchaseType,
            ["iosMediationNetwork"] = IosMediationNetwork,
        };

    /// <summary>
    /// Applies schema mappings. Empty mappings → <paramref name="paramsEl"/> unchanged.
    /// </summary>
    public static JsonElement ApplyMappings(
        JsonElement paramsEl,
        IReadOnlyDictionary<string, RpcMap.MappingSpec> mappings)
    {
        if (mappings.Count == 0)
            return paramsEl;

        var source = paramsEl.ValueKind is JsonValueKind.Object
            ? JsonNode.Parse(paramsEl.GetRawText()) as JsonObject ?? new JsonObject()
            : new JsonObject();

        var result = new JsonObject();
        foreach (var (targetPointer, spec) in mappings)
        {
            if (!source.TryGetPropertyValue(spec.From, out var value))
                continue;

            if (spec.Path is not null)
            {
                if (!TryGetByPointer(value, spec.Path, out value))
                    continue;
            }

            if (value is null)
                continue;

            var mappedNode = ApplyValueMapOrTransform(value, spec);
            if (mappedNode is null)
                continue;
            SetByPointer(result, targetPointer, mappedNode.DeepClone());
        }

        return JsonSerializer.SerializeToElement(result);
    }

    private static JsonNode? ApplyValueMapOrTransform(JsonNode value, RpcMap.MappingSpec spec)
    {
        if (value is JsonValue jv && jv.TryGetValue<string>(out var s))
        {
            if (spec.ValueMap is not null && spec.ValueMap.TryGetValue(s, out var mapped))
                return JsonValue.Create(mapped);

            if (spec.Transform is not null && Transforms.TryGetValue(spec.Transform, out var transform))
                return transform(value);
        }
        else if (spec.Transform is not null && Transforms.TryGetValue(spec.Transform, out var transform))
        {
            return transform(value);
        }

        return value;
    }

    // js-core getByPointer: strip leading '/', single key only
    private static bool TryGetByPointer(JsonNode? source, string pointer, out JsonNode? value)
    {
        value = null;
        if (source is not JsonObject obj)
            return false;
        var key = pointer.StartsWith('/') ? pointer[1..] : pointer;
        return obj.TryGetPropertyValue(key, out value);
    }

    private static void SetByPointer(JsonObject target, string pointer, JsonNode? value)
    {
        var parts = pointer.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var cursor = target;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (cursor[parts[i]] is not JsonObject next)
            {
                next = new JsonObject();
                cursor[parts[i]] = next;
            }

            cursor = next;
        }

        cursor[parts[^1]] = value;
    }

    private static JsonNode? AndroidLogLevel(JsonNode? value) =>
        value is JsonValue jv && jv.TryGetValue<string>(out var s)
            ? JsonValue.Create(s.ToUpperInvariant())
            : value;

    private static JsonNode? AndroidPurchaseType(JsonNode? value) =>
        value is JsonValue jv && jv.TryGetValue<string>(out var s) && s == "oneTimePurchase"
            ? JsonValue.Create("one_time_purchase")
            : value;

    private static JsonNode? IosMediationNetwork(JsonNode? value)
    {
        if (value is not JsonValue jv || !jv.TryGetValue<string>(out var s))
            return value;

        return s.ToLowerInvariant() switch
        {
            "custom_mediation" => JsonValue.Create("custom"),
            "direct_monetization_network" => JsonValue.Create("directmonetization"),
            _ => value,
        };
    }
}

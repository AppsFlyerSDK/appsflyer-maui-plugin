using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using AppsFlyer.Maui.Generated;

namespace AppsFlyer.Maui.Internal;

/// <summary>
/// Wire response envelope: <c>{ result?, error? }</c>.
/// </summary>
internal sealed class RpcEnvelope
{
    public RpcResult? Result { get; init; }

    public RpcProtocolError? Error { get; init; }
}

internal sealed class RpcResult
{
    /// <summary>Null when the envelope omits <c>success</c> (treated as success).</summary>
    public bool? Success { get; init; }

    public string? Message { get; init; }

    public JsonElement Data { get; init; }

    public string? ErrorType { get; init; }

    /// <summary>Numeric SDK error code emitted flat by iOS AppsFlyerRPC (e.g. code 11 when stopped).</summary>
    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public int? ErrorCode { get; init; }

    public JsonElement Error { get; init; }
}

/// <summary>
/// Protocol-level error (<c>error</c>): 400 / 404 / 422 / 500 / 503.
/// </summary>
internal sealed class RpcProtocolError
{
    public int Code { get; init; }

    public string? Message { get; init; }
}

internal sealed record RpcRequest(string Id, string Method, JsonObject Params);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RpcRequest))]
[JsonSerializable(typeof(RpcEnvelope))]
internal partial class RpcJsonContext : JsonSerializerContext;

/// <summary>
/// Ports js-core <c>applyMappings</c>/<c>resolveRpc</c>: publicApi params → platform wire params.
/// </summary>
internal static class RpcResolver
{
    public static JsonObject ApplyMappings(
        JsonObject source,
        IReadOnlyDictionary<string, RpcMap.MappingSpec> mappings)
    {
        var result = new JsonObject();
        foreach (var (targetPointer, spec) in mappings)
        {
            if (!source.TryGetPropertyValue(spec.From, out var value))
                continue;

            // js-core getByPointer: strip leading '/', single key only
            if (spec.Path is { } path &&
                (value is not JsonObject obj ||
                 !obj.TryGetPropertyValue(path.StartsWith('/') ? path[1..] : path, out value)))
            {
                continue;
            }

            if (value is null)
                continue;

            SetByPointer(result, targetPointer, ApplyValueMapOrTransform(value, spec).DeepClone());
        }

        return result;
    }

    private static JsonNode ApplyValueMapOrTransform(JsonNode value, RpcMap.MappingSpec spec)
    {
        if (value is not JsonValue jv || !jv.TryGetValue<string>(out var s))
            return value;
        if (spec.ValueMap is not null && spec.ValueMap.TryGetValue(s, out var mapped))
            return JsonValue.Create(mapped);

        // al: named transforms that change string values; unknown names fall through (ValueMap often covers mediation)
        var transformed = spec.Transform switch
        {
            "androidLogLevel" => s.ToUpperInvariant(),
            "androidPurchaseType" => s == "oneTimePurchase" ? "one_time_purchase" : s,
            "iosPurchaseType" => s == "one_time_purchase" ? "oneTimePurchase" : s,
            "iosMediationNetwork" => s.ToLowerInvariant() switch
            {
                "custom_mediation" => "custom",
                "direct_monetization_network" => "directmonetization",
                _ => s,
            },
            _ => null,
        };
        return transformed is not null ? JsonValue.Create(transformed) : value;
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
}

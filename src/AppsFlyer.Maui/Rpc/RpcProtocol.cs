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

/// <summary>
/// Native push envelope: <c>{ event, data? }</c>.
/// </summary>
internal sealed class RpcEventEnvelope
{
    public string? Event { get; init; }

    public JsonElement Data { get; init; }

    public static RpcEventEnvelope? TryParse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonSerializer.Deserialize(json, RpcJsonContext.Default.RpcEventEnvelope);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>
/// SDK result payload inside the envelope (<c>result</c>).
/// </summary>
internal sealed class RpcResult
{
    public bool Success { get; init; }

    public string? Message { get; init; }

    public JsonElement Data { get; init; }

    public string? ErrorType { get; init; }

    /// <summary>Android SDK error code (<c>errorCode</c>); iOS nests it in <see cref="Error"/> instead.</summary>
    public JsonElement ErrorCode { get; init; }

    /// <summary>
    /// SDK failure details when <see cref="Success"/> is false.
    /// </summary>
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

internal sealed record RpcRequest(string Id, string Method, JsonElement Params);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RpcRequest))]
[JsonSerializable(typeof(RpcEnvelope))]
[JsonSerializable(typeof(RpcEventEnvelope))]
[JsonSerializable(typeof(JsonElement))]
[JsonSerializable(typeof(JsonObject))]
internal partial class RpcJsonContext : JsonSerializerContext;

/// <summary>
/// Ports js-core <c>applyMappings</c>/<c>resolveRpc</c>: publicApi params → platform wire params.
/// </summary>
internal static class RpcResolver
{
    // al: named transforms that change string values; unknown names fall through (ValueMap often covers mediation)
    private static readonly Dictionary<string, Func<string, string>> Transforms =
        new(StringComparer.Ordinal)
        {
            ["androidLogLevel"] = s => s.ToUpperInvariant(),
            ["androidPurchaseType"] = s => s == "oneTimePurchase" ? "one_time_purchase" : s,
            ["iosPurchaseType"] = s => s == "one_time_purchase" ? "oneTimePurchase" : s,
            ["iosMediationNetwork"] = s => s.ToLowerInvariant() switch
            {
                "custom_mediation" => "custom",
                "direct_monetization_network" => "directmonetization",
                _ => s,
            },
        };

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
        if (spec.Transform is not null && Transforms.TryGetValue(spec.Transform, out var transform))
            return JsonValue.Create(transform(s));
        return value;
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

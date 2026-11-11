using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppsFlyer.Maui.Core;

/// <summary>
/// Wire response envelope: <c>{ id, result?, error? }</c>.
/// </summary>
internal sealed class RpcEnvelope
{
    public string? Id { get; init; }

    public RpcResult? Result { get; init; }

    public RpcProtocolError? Error { get; init; }

    public static RpcEnvelope Parse(string json)
    {
        ArgumentException.ThrowIfNullOrEmpty(json);

        var envelope = JsonSerializer.Deserialize(json, RpcJsonContext.Default.RpcEnvelope)
            ?? throw new JsonException("RPC envelope deserialized to null.");

        return envelope;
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

internal sealed class RpcRequest
{
    public RpcRequest(string id, string method, JsonElement parameters)
    {
        Id = id;
        Method = method;
        Params = parameters;
    }

    public string Id { get; }

    public string Method { get; }

    [JsonPropertyName("params")]
    public JsonElement Params { get; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(RpcRequest))]
[JsonSerializable(typeof(RpcEnvelope))]
[JsonSerializable(typeof(RpcResult))]
[JsonSerializable(typeof(RpcProtocolError))]
[JsonSerializable(typeof(RpcEventEnvelope))]
[JsonSerializable(typeof(JsonElement))]
internal partial class RpcJsonContext : JsonSerializerContext;

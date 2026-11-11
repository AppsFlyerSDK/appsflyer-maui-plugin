using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppsFlyer.Maui.Core;

/// <summary>
/// Native push envelope: <c>{ event, data? }</c>.
/// </summary>
internal sealed class RpcEventEnvelope
{
    [JsonPropertyName("event")]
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

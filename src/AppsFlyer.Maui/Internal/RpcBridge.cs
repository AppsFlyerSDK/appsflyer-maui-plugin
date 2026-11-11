using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;
using AppsFlyer.Maui.Core;
using AppsFlyer.Maui.Generated;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AppsFlyer.Maui.Internal;

/// <summary>Shared RPC invoke + event routing for the public facade.</summary>
internal sealed class RpcBridge
{
    // STJ is culture-invariant for JSON numbers; the converter only coerces NaN/Infinity → 0 (Unity MiniJSON parity).
    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        options.Converters.Add(new FiniteDoubleJsonConverter());
        return options;
    }

    // al: NaN/Infinity → 0 (Unity MiniJSON parity); facade serializes no float, so double-only
    private sealed class FiniteDoubleJsonConverter : JsonConverter<double>
    {
        public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.GetDouble();

        public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) =>
            writer.WriteNumberValue(double.IsFinite(value) ? value : 0d);
    }

    private readonly RpcClient _client;
    private readonly EventRouter _router;

    public RpcBridge()
    {
        _client = new RpcClient(RpcTransportFactory.Create());
        _router = new EventRouter();
        _client.EventReceived += _router.HandleNativeEventJson;
        Logger = NullLogger<AppsFlyerSdk>.Instance;
    }

    public ILogger<AppsFlyerSdk> Logger { get; set; }

    public EventRouter Router => _router;

    // al: unit-test seam so net10.0 can resolve android/ios wire names
    internal static string? PlatformOverride { get; set; }

    public static string CurrentPlatform =>
        PlatformOverride ??
#if ANDROID
        "android";
#elif IOS
        "ios";
#else
        (OperatingSystem.IsAndroid() ? "android"
            : OperatingSystem.IsIOS() ? "ios"
            : "unsupported");
#endif

    public Task<RpcEnvelope> InvokeAsync(
        string schemaName,
        object? parameters = null,
        CancellationToken cancellationToken = default)
    {
        var platformRpc = RpcMap.ForPlatform(schemaName, CurrentPlatform);
        var wireName = platformRpc?.WireName;
        JsonElement? json = parameters is null ? null : ToJson(parameters);
        json = ApplyParamMappings(platformRpc, json);
        return InvokeLoggedAsync(schemaName, wireName, json, cancellationToken);
    }

    private static JsonElement? ApplyParamMappings(RpcMap.PlatformRpc? platformRpc, JsonElement? parameters)
    {
        if (platformRpc is null || platformRpc.Mappings.Count == 0)
            return parameters;

        var src = parameters ?? JsonSerializer.SerializeToElement(new Dictionary<string, object?>());
        return RpcResolver.ApplyMappings(src, platformRpc.Mappings);
    }

    private async Task<RpcEnvelope> InvokeLoggedAsync(
        string schemaName,
        string? wireName,
        JsonElement? parameters,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        string? requestId = null;
        int? errorCode = null;
        try
        {
            var envelope = await _client.SendAsync(schemaName, wireName, parameters, cancellationToken)
                .ConfigureAwait(false);
            requestId = envelope.Id;
            return envelope;
        }
        catch (AppsFlyerException ex)
        {
            errorCode = ex.Code;
            throw;
        }
        finally
        {
            sw.Stop();
            // Never log parameter values.
            Logger.LogInformation(
                "RPC {Method} requestId={RequestId} errorCode={ErrorCode} durationMs={DurationMs}",
                schemaName,
                requestId,
                errorCode,
                sw.ElapsedMilliseconds);
        }
    }

    public static JsonElement ToJson(object value) =>
        JsonSerializer.SerializeToElement(value, value.GetType(), JsonOptions);

    public static string? ReadString(RpcEnvelope envelope)
    {
        var data = envelope.Result?.Data;
        if (data is not { } el)
            return null;

        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Null or JsonValueKind.Undefined => null,
            _ => el.ToString(),
        };
    }

    public static bool ReadBool(RpcEnvelope envelope) =>
        envelope.Result?.Data is { ValueKind: JsonValueKind.True or JsonValueKind.False } el
        && el.GetBoolean();
}

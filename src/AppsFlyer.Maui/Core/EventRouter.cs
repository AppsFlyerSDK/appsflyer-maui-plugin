using System.Text.Json;
using AppsFlyer.Maui;

namespace AppsFlyer.Maui.Core;

/// <summary>
/// Maps native event names → public callbacks, raises typed args.
/// </summary>
internal sealed class EventRouter
{
    private const string ConversionSuccess = "onConversionDataSuccess";
    private const string ConversionFail = "onConversionDataFail";
    private const string DeepLinking = "onDeepLinking";
    private const string SessionReadyName = "onReady";

    // al: keep hardcode — RpcMap no longer emits unread callbackMappings/EventNames
    private static readonly IReadOnlyDictionary<string, string> NativeToPublic =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["onConversionDataSuccess"] = ConversionSuccess,
            ["onConversionDataFail"] = ConversionFail,
            // Android native
            ["onDeepLinking"] = DeepLinking,
            // iOS native (callbackMappings.ios.onDeepLinking → onDeepLinkReceived)
            ["onDeepLinkReceived"] = DeepLinking,
            ["onSessionReady"] = SessionReadyName,
        };

    public Action<ConversionDataEventArgs>? ConversionDataSuccess { get; set; }

    public Action<ConversionDataFailedEventArgs>? ConversionDataFail { get; set; }

    public Action<DeepLinkEventArgs>? DeepLinkReceived { get; set; }

    public Action<SessionReadyEventArgs>? SessionReady { get; set; }

    public void HandleNativeEventJson(string eventJson)
    {
        var envelope = RpcEventEnvelope.TryParse(eventJson);
        if (envelope?.Event is null)
            return;

        if (!NativeToPublic.TryGetValue(envelope.Event, out var logical))
            return;

        switch (logical)
        {
            case ConversionSuccess:
                ConversionDataSuccess?.Invoke(new ConversionDataEventArgs(ToDictionary(envelope.Data)));
                break;
            case ConversionFail:
                ConversionDataFail?.Invoke(ParseConversionFail(envelope.Data));
                break;
            case DeepLinking:
                DeepLinkReceived?.Invoke(new DeepLinkEventArgs(DeepLink.ParseEventData(envelope.Data)));
                break;
            case SessionReadyName:
                SessionReady?.Invoke(SessionReadyEventArgs.Empty);
                break;
        }
    }

    private static ConversionDataFailedEventArgs ParseConversionFail(JsonElement data)
    {
        string? error = null;
        string? message = null;
        int? code = null;

        if (data.ValueKind == JsonValueKind.Object)
        {
            if (data.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String)
                error = e.GetString();
            if (data.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String)
                message = m.GetString();
            if (data.TryGetProperty("code", out var c) && c.TryGetInt32(out var codeValue))
                code = codeValue;
        }

        return new ConversionDataFailedEventArgs(error, message, code);
    }

    private static IReadOnlyDictionary<string, JsonElement> ToDictionary(JsonElement data)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (data.ValueKind != JsonValueKind.Object)
            return map;

        foreach (var prop in data.EnumerateObject())
            map[prop.Name] = prop.Value.Clone();

        return map;
    }
}

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using AppsFlyer.Maui.Generated;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace AppsFlyer.Maui.Internal;

/// <summary>
/// RPC client for the public facade: <c>maui-N</c> ids, 60s guard, typed failure mapping, and native event routing.
/// </summary>
internal sealed class RpcBridge
{
    private readonly IRpcTransport? _transport;
    private readonly TimeSpan _timeout = TimeSpan.FromSeconds(60);
    private int _nextId = -1;
    private const int MaxLoggedEventNameLength = 64;
    private const int MaxTrackedUnknownEvents = 32;
    private readonly ConcurrentDictionary<string, byte> _unknownEventNames = new(StringComparer.Ordinal);

    // net10.0 / Windows / Mac Catalyst get no transport; calls fail in SendAsync.
    public RpcBridge()
#if ANDROID
        : this(new Platforms.Android.AndroidRpcTransport())
#elif IOS
        : this(new Platforms.iOS.IosRpcTransport())
#endif
    {
    }

    // al: timeout is a test hook for the 60s guard without waiting a full minute
    internal RpcBridge(IRpcTransport transport, TimeSpan? timeout = null)
    {
        _transport = transport;
        _timeout = timeout ?? _timeout;
        transport.EventReceived += HandleNativeEventJson;
    }

    public ILogger<AppsFlyerSdk> Logger { get; set; } = NullLogger<AppsFlyerSdk>.Instance;

    public Action<ConversionDataEventArgs>? ConversionDataSuccess { get; set; }

    public Action<ConversionDataFailedEventArgs>? ConversionDataFail { get; set; }

    public Action<DeepLinkEventArgs>? DeepLinkReceived { get; set; }

    public Action<SessionReadyEventArgs>? SessionReady { get; set; }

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

    /// <summary>Sends <paramref name="parameters"/> (publicApi shape, see <see cref="RpcJson"/>) after platform mappings.</summary>
    public Task<RpcEnvelope> InvokeAsync(
        string schemaName,
        JsonObject? parameters = null,
        CancellationToken cancellationToken = default)
    {
        var platformRpc = RpcMap.ForPlatform(schemaName, CurrentPlatform);
        if (platformRpc is not null && parameters is not null)
            parameters = RpcResolver.ApplyMappings(parameters, platformRpc.Mappings);

        return SendAsync(schemaName, platformRpc?.WireName, parameters, cancellationToken);
    }

    /// <summary>
    /// Sends <c>{ id, method, params }</c>, waits up to the timeout, parses the envelope, and logs without parameter values.
    /// Throws <see cref="PlatformNotSupportedException"/> when <paramref name="wireName"/> is null
    /// (platform lacks the method). Protocol / SDK failures, and empty or malformed responses
    /// (<see cref="AppsFlyerExceptionKind.Protocol"/>, null code), become <see cref="AppsFlyerException"/>.
    /// An envelope with neither <c>result</c> nor <c>error</c> is returned as success (iOS void-response shape).
    /// </summary>
    internal async Task<RpcEnvelope> SendAsync(
        string method,
        string? wireName,
        JsonObject? parameters = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var id = $"maui-{Interlocked.Increment(ref _nextId)}";
        int? errorCode = null;
        try
        {
            if (wireName is null)
                throw new PlatformNotSupportedException($"RPC method '{method}' is not supported on this platform.");

            if (_transport is null)
            {
                throw new PlatformNotSupportedException(
                    "AppsFlyer.Maui supports Android and iOS only. Windows and Mac Catalyst are not supported.");
            }

            var requestJson = JsonSerializer.Serialize(
                new RpcRequest(id, wireName, parameters ?? new JsonObject()),
                RpcJsonContext.Default.RpcRequest);

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeout);

            string responseJson;
            try
            {
                // On timeout, RpcCallbackTask TrySetCanceled wins; late native callbacks hit TrySetResult (no-op).
                responseJson = await _transport.ExecuteAsync(requestJson, timeoutCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new TimeoutException(
                    $"RPC call '{method}' (id={id}) timed out after {_timeout.TotalSeconds} seconds.");
            }
            catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(ex.Message, ex, cancellationToken);
            }

            RpcEnvelope envelope;
            try
            {
                envelope = JsonSerializer.Deserialize(responseJson, RpcJsonContext.Default.RpcEnvelope)
                    ?? throw new JsonException("RPC envelope deserialized to null.");
            }
            catch (Exception ex) when (ex is JsonException or ArgumentException)
            {
                throw new AppsFlyerException(
                    AppsFlyerExceptionKind.Protocol,
                    null,
                    $"RPC call '{method}' (id={id}) returned an empty or malformed response.",
                    ex);
            }

            ThrowIfFailed(method, envelope);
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
                method,
                id,
                errorCode,
                sw.ElapsedMilliseconds);
        }
    }

    // al: keep hardcode — RpcMap no longer emits unread callbackMappings/EventNames
    internal void HandleNativeEventJson(string eventJson)
    {
        if (string.IsNullOrWhiteSpace(eventJson))
            return;

        try
        {
            using var doc = JsonDocument.Parse(eventJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                !doc.RootElement.TryGetProperty("event", out var ev) ||
                ev.ValueKind != JsonValueKind.String)
            {
                // Never log payload values.
                Logger.LogWarning("AppsFlyer dropped native event without a string 'event' name");
                return;
            }

            // Missing / non-object data stays default (Undefined); the parsers below treat that as empty.
            doc.RootElement.TryGetProperty("data", out var data);
            var eventName = ev.GetString();
            switch (eventName)
            {
                case "onConversionDataSuccess":
                    ConversionDataSuccess?.Invoke(new ConversionDataEventArgs(RpcJson.ToDictionary(data)));
                    break;
                case "onConversionDataFail":
                    ConversionDataFail?.Invoke(ParseConversionFail(data));
                    break;
                case "onDeepLinking": // Android
                case "onDeepLinkReceived": // iOS (callbackMappings.ios.onDeepLinking)
                    DeepLinkReceived?.Invoke(new DeepLinkEventArgs(DeepLink.ParseEventData(data)));
                    break;
                case "onSessionReady":
                    SessionReady?.Invoke(new SessionReadyEventArgs());
                    break;
                default:
                    LogUnknownEvent(eventName);
                    break;
            }
        }
        catch (JsonException)
        {
            // Never log payload values.
            Logger.LogWarning("AppsFlyer dropped malformed native event JSON");
        }
        catch (Exception ex)
        {
            // Native callback thread: nothing may escape. Type only; messages could echo payload values.
            Logger.LogWarning("AppsFlyer dropped native event after {ExceptionType}", ex.GetType().Name);
        }
    }

    // Newer native SDKs may add events this layer does not know; warn once per distinct name, then Debug.
    private void LogUnknownEvent(string? eventName)
    {
        var name = eventName is { Length: > MaxLoggedEventNameLength }
            ? eventName[..MaxLoggedEventNameLength]
            : eventName;

        if (name is not null && _unknownEventNames.Count < MaxTrackedUnknownEvents && _unknownEventNames.TryAdd(name, 0))
            Logger.LogWarning("AppsFlyer dropped unknown native event {EventName} (logged once)", name);
        else
            Logger.LogDebug("AppsFlyer dropped unknown native event {EventName}", name);
    }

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

    private static void ThrowIfFailed(string method, RpcEnvelope envelope)
    {
        if (envelope.Error is { } protocolError)
        {
            var message = string.IsNullOrEmpty(protocolError.Message)
                ? $"RPC protocol error {protocolError.Code} for '{method}'."
                : protocolError.Message;

            throw new AppsFlyerException(AppsFlyerExceptionKind.Protocol, protocolError.Code, message);
        }

        // Only explicit success:false is an SDK failure; omitted success (null) matches empty-envelope parity.
        if (envelope.Result is { Success: false } result)
        {
            var code = TryGetSdkCode(result);
            var message = !string.IsNullOrEmpty(result.Message)
                ? result.Message
                : TryGetSdkMessage(result) ?? $"RPC SDK call '{method}' failed.";

            throw new AppsFlyerException(AppsFlyerExceptionKind.Sdk, code, message);
        }
    }

    private static int? TryGetSdkCode(RpcResult result)
    {
        if (result.Error.ValueKind == JsonValueKind.Object &&
            result.Error.TryGetProperty("code", out var codeElement) &&
            codeElement.TryGetInt32(out var code))
        {
            return code;
        }

        if (result.ErrorCode.ValueKind == JsonValueKind.Number &&
            result.ErrorCode.TryGetInt32(out code))
        {
            return code;
        }

        return null;
    }

    private static string? TryGetSdkMessage(RpcResult result)
    {
        if (result.Error.ValueKind == JsonValueKind.Object &&
            result.Error.TryGetProperty("message", out var messageElement) &&
            messageElement.ValueKind == JsonValueKind.String)
        {
            return messageElement.GetString();
        }

        if (result.Error.ValueKind == JsonValueKind.String)
        {
            return result.Error.GetString();
        }

        if (!string.IsNullOrEmpty(result.ErrorType))
        {
            return result.ErrorType;
        }

        return null;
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
}

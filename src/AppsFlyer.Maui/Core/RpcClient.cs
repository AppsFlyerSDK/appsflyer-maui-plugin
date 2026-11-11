using System.Text.Json;
using AppsFlyer.Maui;

namespace AppsFlyer.Maui.Core;

/// <summary>
/// RPC client: <c>maui-N</c> ids, JSON serialization, 60s guard, typed failure mapping.
/// </summary>
internal sealed class RpcClient
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    private static readonly JsonElement EmptyParams =
        JsonSerializer.Deserialize("{}", RpcJsonContext.Default.JsonElement);

    private readonly IRpcTransport _transport;
    private readonly TimeSpan _timeout;
    private int _nextId = -1;

    public RpcClient(IRpcTransport transport)
        : this(transport, DefaultTimeout)
    {
    }

    // al: test hook for 60s guard without waiting a full minute
    internal RpcClient(IRpcTransport transport, TimeSpan timeout)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
        if (timeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(timeout));
        _timeout = timeout;
    }

    public event Action<string>? EventReceived
    {
        add => _transport.EventReceived += value;
        remove => _transport.EventReceived -= value;
    }

    /// <summary>
    /// Builds <c>{ id: "maui-N", method, params }</c>, waits up to the timeout, parses the envelope.
    /// Throws <see cref="PlatformNotSupportedException"/> when <paramref name="platformWireName"/> is null
    /// (platform lacks the method). Protocol / SDK failures become <see cref="AppsFlyerException"/>.
    /// </summary>
    public async Task<RpcEnvelope> SendAsync(
        string method,
        string? platformWireName,
        JsonElement? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(method);

        if (platformWireName is null)
        {
            throw new PlatformNotSupportedException(
                $"RPC method '{method}' is not supported on this platform.");
        }

        ArgumentException.ThrowIfNullOrEmpty(platformWireName);

        var id = $"maui-{Interlocked.Increment(ref _nextId)}";
        var paramsElement = NormalizeParams(parameters);
        var request = new RpcRequest(id, platformWireName, paramsElement);
        var requestJson = JsonSerializer.Serialize(request, RpcJsonContext.Default.RpcRequest);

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

        var envelope = RpcEnvelope.Parse(responseJson);
        ThrowIfFailed(method, envelope);
        return envelope;
    }

    private static void ThrowIfFailed(string method, RpcEnvelope envelope)
    {
        if (envelope.Error is { } protocolError)
        {
            var message = string.IsNullOrEmpty(protocolError.Message)
                ? $"RPC protocol error {protocolError.Code} for '{method}'."
                : protocolError.Message;

            throw new AppsFlyerException(AppsFlyerExceptionKind.Protocol, protocolError.Code, message);
        }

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
            return code;

        return null;
    }

    private static string? TryGetSdkMessage(RpcResult result)
    {
        if (result.Error.ValueKind == JsonValueKind.Object &&
            result.Error.TryGetProperty("message", out var messageElement) &&
            messageElement.ValueKind == JsonValueKind.String)
            return messageElement.GetString();

        if (result.Error.ValueKind == JsonValueKind.String)
            return result.Error.GetString();

        if (!string.IsNullOrEmpty(result.ErrorType))
            return result.ErrorType;

        return null;
    }

    private static JsonElement NormalizeParams(JsonElement? parameters)
    {
        if (parameters is not { } value)
            return EmptyParams;

        return value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null
            ? EmptyParams
            : value;
    }
}

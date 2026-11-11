using System.Text.Json;

namespace AppsFlyer.Maui.Core;

/// <summary>
/// First RPC client: <c>maui-N</c> ids, JSON serialization, 60s guard, envelope parse.
/// </summary>
internal sealed class RpcClient
{
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    private static readonly JsonElement EmptyParams =
        JsonSerializer.Deserialize("{}", RpcJsonContext.Default.JsonElement);

    private readonly IRpcTransport _transport;
    private int _nextId = -1;

    public RpcClient(IRpcTransport transport)
    {
        _transport = transport ?? throw new ArgumentNullException(nameof(transport));
    }

    public event Action<string>? EventReceived
    {
        add => _transport.EventReceived += value;
        remove => _transport.EventReceived -= value;
    }

    /// <summary>
    /// Builds <c>{ id: "maui-N", method, params }</c>, waits up to the timeout, parses the envelope.
    /// </summary>
    public async Task<RpcEnvelope> SendAsync(
        string method,
        JsonElement? parameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(method);

        var id = $"maui-{Interlocked.Increment(ref _nextId)}";
        var paramsElement = NormalizeParams(parameters);
        var request = new RpcRequest(id, method, paramsElement);
        var requestJson = JsonSerializer.Serialize(request, RpcJsonContext.Default.RpcRequest);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(DefaultTimeout);

        string responseJson;
        try
        {
            responseJson = await _transport.ExecuteAsync(requestJson, timeoutCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"RPC call '{method}' (id={id}) timed out after {DefaultTimeout.TotalSeconds} seconds.");
        }

        return RpcEnvelope.Parse(responseJson);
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

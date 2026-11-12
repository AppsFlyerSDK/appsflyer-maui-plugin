namespace AppsFlyer.Maui.Internal;

/// <summary>
/// Platform RPC bridge seam: send a JSON request and receive response / event JSON.
/// </summary>
internal interface IRpcTransport
{
    /// <summary>
    /// Sends a wire JSON request and returns the raw response envelope JSON.
    /// </summary>
    Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default);

    /// <summary>
    /// Raised when the native bridge pushes an event JSON payload.
    /// </summary>
    event Action<string>? EventReceived;
}

internal static class RpcCallbackTask
{
    public static Task<string> Run(string requestJson, Action<string, Action<string>> invoke, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requestJson);

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<string>(cancellationToken);

        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registration = cancellationToken.Register(static state =>
        {
            var source = (TaskCompletionSource<string>)state!;
            source.TrySetCanceled();
        }, tcs);

        try
        {
            invoke(requestJson, response =>
            {
                registration.Dispose();
                // TrySetResult is a no-op after timeout/cancel — drops late native envelopes.
                tcs.TrySetResult(response ?? string.Empty);
            });
        }
        catch
        {
            registration.Dispose();
            throw;
        }

        return tcs.Task;
    }
}

/// <summary>
/// Serial Android RPC queue (D6). Lives in shared code so net10.0 unit tests can cover order without an android TFM.
/// </summary>
internal sealed class AndroidRpcExecutor
{
    // al: FIFO release of SemaphoreSlim async waiters is an implementation detail, not a documented guarantee;
    // Init relies on it so setPluginInfo reaches native before init.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<string> ExecuteAsync(
        string requestJson,
        Func<string, CancellationToken, Task<string>> invoke,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Shim executeJson blocks until the SDK answers; keep it off the caller (often UI) thread so the timeout can fire.
            return await Task.Run(() => invoke(requestJson, cancellationToken)).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }
}

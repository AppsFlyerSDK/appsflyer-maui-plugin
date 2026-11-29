using Microsoft.Extensions.Logging;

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
        var registration = cancellationToken.Register(
            static (state, token) => ((TaskCompletionSource<string>)state!).TrySetCanceled(token),
            tcs);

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
/// Cancellation means "stop waiting", not "undo": the native call keeps running and the gate stays held until it ends.
/// </summary>
internal sealed class AndroidRpcExecutor
{
    private static readonly TimeSpan DefaultStallWarning = TimeSpan.FromSeconds(60);

    // al: FIFO release of SemaphoreSlim async waiters is an implementation detail, not a documented guarantee;
    // Init relies on it so setPluginInfo reaches native before init.
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Func<ILogger> _logger;
    private readonly TimeSpan _stallWarning;

    // al: default logger follows the app-configured SDK logger, so AndroidRpcTransport needs no wiring.
    public AndroidRpcExecutor(Func<ILogger>? logger = null, TimeSpan? stallWarning = null)
    {
        _logger = logger ?? (() => AppsFlyerSdk.Default.Bridge.Logger);
        _stallWarning = stallWarning ?? DefaultStallWarning;
    }

    /// <summary>
    /// Runs <paramref name="invoke"/> one at a time. If <paramref name="cancellationToken"/> fires first the caller gets
    /// <see cref="OperationCanceledException"/>, but the native call may still take effect (outcome unknown). If the native
    /// call already finished successfully, its result is returned instead.
    /// </summary>
    public async Task<string> ExecuteAsync(
        string requestJson,
        Func<string, CancellationToken, Task<string>> invoke,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        Task<string> work;
        try
        {
            work = invoke(requestJson, cancellationToken);
        }
        catch
        {
            _gate.Release();
            throw;
        }

        try
        {
            // invoke may ignore the token (AndroidRpcTransport does), so race it for the caller's timeout / cancel.
            return await work.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (work.IsCompletedSuccessfully)
        {
            // Token fired as native finished: the side effect happened, so report it.
            return work.Result;
        }
        finally
        {
            if (work.IsCompleted)
            {
                _gate.Release();
            }
            else
            {
                // Cancelled while native is still running: keep serializing until it finishes, and observe its fault.
                _ = work.ContinueWith(
                    static (t, s) =>
                    {
                        _ = t.Exception;
                        ((SemaphoreSlim)s!).Release();
                    },
                    _gate,
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
                _ = WarnIfStalledAsync(work);
            }
        }
    }

    // Log only: a native call that never returns holds the gate, so later RPCs queue behind it.
    private async Task WarnIfStalledAsync(Task work)
    {
        using var stopWatching = new CancellationTokenSource();
        var delay = Task.Delay(_stallWarning, stopWatching.Token);
        var first = await Task.WhenAny(work, delay).ConfigureAwait(false);
        if (first == work)
        {
            stopWatching.Cancel();
            return;
        }

        _logger().LogWarning(
            "AppsFlyer native RPC still running {StallSeconds}s after cancellation; later RPCs wait behind it",
            _stallWarning.TotalSeconds);
    }
}

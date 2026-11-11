using System.Threading.Channels;

namespace AppsFlyer.Maui.Core;

/// <summary>
/// Serial Android RPC queue (D6). Lives in Core so net10.0 unit tests can cover order without an android TFM.
/// </summary>
internal sealed class AndroidRpcExecutor
{
    private readonly Channel<WorkItem> _queue = Channel.CreateUnbounded<WorkItem>(
        new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false,
        });

    public AndroidRpcExecutor()
    {
        _ = Task.Run(ProcessQueueAsync);
    }

    public Task<string> ExecuteAsync(
        string requestJson,
        Func<string, CancellationToken, Task<string>> invoke,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(requestJson);
        ArgumentNullException.ThrowIfNull(invoke);

        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<string>(cancellationToken);

        var tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var item = new WorkItem(requestJson, invoke, tcs, cancellationToken);

        if (!_queue.Writer.TryWrite(item))
            return Task.FromException<string>(new InvalidOperationException("Android RPC queue is closed."));

        return tcs.Task;
    }

    private async Task ProcessQueueAsync()
    {
        await foreach (var item in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                if (item.CancellationToken.IsCancellationRequested)
                {
                    item.Completion.TrySetCanceled(item.CancellationToken);
                    continue;
                }

                // al: serial await only; pool/Task.Run removed — concurrency was already 1
                var response = await item.Invoke(item.RequestJson, item.CancellationToken).ConfigureAwait(false);
                item.Completion.TrySetResult(response);
            }
            catch (OperationCanceledException oce)
            {
                item.Completion.TrySetCanceled(oce.CancellationToken);
            }
            catch (Exception ex)
            {
                item.Completion.TrySetException(ex);
            }
        }
    }

    private sealed record WorkItem(
        string RequestJson,
        Func<string, CancellationToken, Task<string>> Invoke,
        TaskCompletionSource<string> Completion,
        CancellationToken CancellationToken);
}

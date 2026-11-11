namespace AppsFlyer.Maui.Core;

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

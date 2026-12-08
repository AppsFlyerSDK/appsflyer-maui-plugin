using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class RpcCallbackTaskTests
{
    [Fact]
    public async Task Normal_callback_completes_with_response()
    {
        var task = RpcCallbackTask.Run("{}", (_, callback) => callback("""{"id":"maui-0"}"""), CancellationToken.None);

        Assert.Equal("""{"id":"maui-0"}""", await task);
    }

    [Fact]
    public async Task Null_native_response_completes_with_empty_string()
    {
        var task = RpcCallbackTask.Run("{}", (_, callback) => callback(null!), CancellationToken.None);

        Assert.Equal(string.Empty, await task);
    }

    [Fact]
    public async Task Late_callback_after_cancellation_is_dropped()
    {
        Action<string>? captured = null;
        using var cts = new CancellationTokenSource();
        var task = RpcCallbackTask.Run("{}", (_, callback) => captured = callback, cts.Token);

        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);

        captured!("""{"id":"maui-0","result":{"success":true}}""");
        Assert.True(task.IsCanceled);
    }

    [Fact]
    public void Cancelled_token_returns_cancelled_task_without_invoking()
    {
        var invoked = false;
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var task = RpcCallbackTask.Run("{}", (_, _) => invoked = true, cts.Token);

        Assert.True(task.IsCanceled);
        Assert.False(invoked);
    }

    [Fact]
    public void Throwing_invoke_rethrows_synchronously_and_disposes_registration()
    {
        var boom = new InvalidOperationException("native bridge unavailable");

        var liveRegistrationSwitches = ContextSwitchesOnCancel(ct => RpcCallbackTask.Run("{}", (_, _) => { }, ct));
        var thrown = (Exception?)null;
        var abandonedRegistrationSwitches = ContextSwitchesOnCancel(ct =>
            thrown = Record.Exception(() => { _ = RpcCallbackTask.Run("{}", (_, _) => throw boom, ct); }));

        Assert.Same(boom, thrown);
        Assert.True(liveRegistrationSwitches > 0);
        Assert.Equal(0, abandonedRegistrationSwitches);
    }

    // Register() captures the ExecutionContext, so cancelling a token with a live registration switches
    // into that context and fires the AsyncLocal change handler; a disposed registration never runs.
    private static int ContextSwitchesOnCancel(Action<CancellationToken> run)
    {
        var switches = 0;
        var probe = new AsyncLocal<string?>(args =>
        {
            if (args.ThreadContextChanged)
                switches++;
        });
        using var cts = new CancellationTokenSource();

        probe.Value = "registered";
        run(cts.Token);
        probe.Value = null;
        switches = 0;

        cts.Cancel();
        return switches;
    }
}

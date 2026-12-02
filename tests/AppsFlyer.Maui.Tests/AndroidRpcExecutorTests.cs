using System.Text.Json;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class AndroidRpcExecutorTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task ExecuteAsync_preserves_serial_completion_order()
    {
        var executor = new AndroidRpcExecutor();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var slowStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var order = new List<string>();
        var lockObj = new object();

        async Task<string> Invoke(string json, CancellationToken ct)
        {
            var method = JsonElement.Parse(json).GetProperty("method").GetString()!;
            if (method == "slow")
            {
                slowStarted.TrySetResult();
                await gate.Task.WaitAsync(ct);
            }

            lock (lockObj)
                order.Add(method);
            return """{"id":"x","result":{"success":true}}""";
        }

        var slow = executor.ExecuteAsync("""{"id":"1","method":"slow","params":{}}""", Invoke, CancellationToken.None);
        var fast = executor.ExecuteAsync("""{"id":"2","method":"fast","params":{}}""", Invoke, CancellationToken.None);

        await slowStarted.Task.WaitAsync(Timeout);
        gate.SetResult();

        await Task.WhenAll(slow, fast);
        Assert.Equal(["slow", "fast"], order);
    }

    [Fact]
    public async Task Blocking_invoke_does_not_block_the_caller()
    {
        var executor = new AndroidRpcExecutor();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var secondInvoked = false;

        var first = executor.ExecuteAsync(
            "1",
            (_, _) => Task.Run(() =>
            {
                entered.TrySetResult();
                Assert.True(release.Wait(Timeout));
                return "done";
            }),
            CancellationToken.None);
        var second = executor.ExecuteAsync(
            "2",
            (_, _) => { secondInvoked = true; return Task.FromResult("next"); },
            CancellationToken.None);

        Assert.False(first.IsCompleted);
        await entered.Task.WaitAsync(Timeout);
        Assert.False(first.IsCompleted);
        Assert.False(secondInvoked);

        release.Set();

        Assert.Equal("done", await first.WaitAsync(Timeout));
        Assert.Equal("next", await second.WaitAsync(Timeout));
        Assert.True(secondInvoked);
    }

    [Fact]
    public async Task Item_cancelled_while_queued_completes_cancelled_at_once_and_queue_continues()
    {
        var executor = new AndroidRpcExecutor();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cts = new CancellationTokenSource();
        var secondInvoked = false;

        var first = executor.ExecuteAsync("1", async (_, _) => { await gate.Task; return "first"; }, CancellationToken.None);
        var second = executor.ExecuteAsync(
            "2",
            (_, _) => { secondInvoked = true; return Task.FromResult("second"); },
            cts.Token);
        var third = executor.ExecuteAsync("3", (_, _) => Task.FromResult("third"), CancellationToken.None);

        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second.WaitAsync(Timeout));
        Assert.True(second.IsCanceled);
        Assert.False(first.IsCompleted);

        gate.SetResult();

        Assert.Equal("first", await first.WaitAsync(Timeout));
        Assert.False(secondInvoked);
        Assert.Equal("third", await third.WaitAsync(Timeout));
    }

    [Fact]
    public async Task Failing_item_faults_its_task_and_queue_continues()
    {
        var executor = new AndroidRpcExecutor();
        var boom = new InvalidOperationException("boom");

        var failing = executor.ExecuteAsync("1", (_, _) => throw boom, CancellationToken.None);
        var next = executor.ExecuteAsync("2", (_, _) => Task.FromResult("ok"), CancellationToken.None);

        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() => failing.WaitAsync(Timeout));
        Assert.Same(boom, thrown);
        Assert.Equal("ok", await next.WaitAsync(Timeout));
    }

    [Fact]
    public async Task Already_cancelled_token_returns_cancelled_task_without_invoking()
    {
        var executor = new AndroidRpcExecutor();
        var invoked = false;

        var task = executor.ExecuteAsync(
            "1",
            (_, _) => { invoked = true; return Task.FromResult("x"); },
            new CancellationToken(canceled: true));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.WaitAsync(Timeout));
        Assert.True(task.IsCanceled);
        Assert.False(invoked);
    }

    [Fact]
    public async Task Invoke_cancelled_for_its_own_token_cancels_task_and_queue_continues()
    {
        var executor = new AndroidRpcExecutor();
        using var cts = new CancellationTokenSource();

        var cancelled = executor.ExecuteAsync(
            "1",
            (_, ct) =>
            {
                cts.Cancel();
                ct.ThrowIfCancellationRequested();
                return Task.FromResult("unreachable");
            },
            cts.Token);
        var next = executor.ExecuteAsync("2", (_, _) => Task.FromResult("ok"), CancellationToken.None);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled.WaitAsync(Timeout));
        Assert.True(cancelled.IsCanceled);
        Assert.Equal("ok", await next.WaitAsync(Timeout));
    }

    [Fact]
    public async Task Cancel_during_invoke_WaitAsync_releases_gate_for_next_call()
    {
        var executor = new AndroidRpcExecutor();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var hang = new ManualResetEventSlim();
        using var cts = new CancellationTokenSource();

        var first = executor.ExecuteAsync(
            "1",
            (_, ct) => Task.Run(() =>
            {
                started.TrySetResult();
                hang.Wait();
                return "late";
            }, CancellationToken.None).WaitAsync(ct),
            cts.Token);

        await started.Task.WaitAsync(Timeout);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(Timeout));

        var second = executor.ExecuteAsync("2", (_, _) => Task.FromResult("ok"), CancellationToken.None);
        Assert.Equal("ok", await second.WaitAsync(Timeout));

        hang.Set();
    }

    [Fact]
    public async Task Cancel_with_token_ignoring_invoke_returns_at_once_but_holds_gate_until_native_finishes()
    {
        var executor = new AndroidRpcExecutor();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var hang = new ManualResetEventSlim();
        using var cts = new CancellationTokenSource();
        var secondInvoked = false;

        // Mirrors AndroidRpcTransport: the native call ignores the token.
        var first = executor.ExecuteAsync(
            "1",
            (_, _) => Task.Run(() =>
            {
                started.TrySetResult();
                Assert.True(hang.Wait(Timeout));
                return "late";
            }, CancellationToken.None),
            cts.Token);
        var second = executor.ExecuteAsync(
            "2",
            (_, _) => { secondInvoked = true; return Task.FromResult("second"); },
            CancellationToken.None);

        await started.Task.WaitAsync(Timeout);
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(Timeout));
        Assert.True(first.IsCanceled);
        Assert.False(second.IsCompleted);
        Assert.False(secondInvoked);

        hang.Set();

        Assert.Equal("second", await second.WaitAsync(Timeout));
        Assert.True(secondInvoked);
        Assert.Equal("third", await executor.ExecuteAsync("3", (_, _) => Task.FromResult("third"), CancellationToken.None).WaitAsync(Timeout));
    }

    [Fact]
    public async Task Cancel_with_token_ignoring_invoke_that_later_faults_releases_gate_and_observes_fault()
    {
        var executor = new AndroidRpcExecutor();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var hang = new ManualResetEventSlim();
        using var cts = new CancellationTokenSource();
        var boom = new InvalidOperationException("late native fault");
        var secondInvoked = false;
        AggregateException? unobserved = null;
        EventHandler<UnobservedTaskExceptionEventArgs> onUnobserved = (_, e) =>
        {
            if (e.Exception.Flatten().InnerExceptions.Contains(boom))
            {
                Volatile.Write(ref unobserved, e.Exception);
                e.SetObserved();
            }
        };

        string FaultAfterRelease()
        {
            started.TrySetResult();
            Assert.True(hang.Wait(Timeout));
            throw boom;
        }

        TaskScheduler.UnobservedTaskException += onUnobserved;
        try
        {
            var first = executor.ExecuteAsync(
                "1",
                (_, _) => Task.Run(FaultAfterRelease, CancellationToken.None),
                cts.Token);
            var second = executor.ExecuteAsync(
                "2",
                (_, _) => { secondInvoked = true; return Task.FromResult("second"); },
                CancellationToken.None);

            await started.Task.WaitAsync(Timeout);
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first.WaitAsync(Timeout));
            Assert.True(first.IsCanceled);
            Assert.False(second.IsCompleted);
            Assert.False(secondInvoked);

            hang.Set();

            Assert.Equal("second", await second.WaitAsync(Timeout));
            Assert.True(secondInvoked);
            Assert.Equal("third", await executor.ExecuteAsync("3", (_, _) => Task.FromResult("third"), CancellationToken.None).WaitAsync(Timeout));

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();

            Assert.Null(Volatile.Read(ref unobserved));
        }
        finally
        {
            hang.Set();
            TaskScheduler.UnobservedTaskException -= onUnobserved;
        }
    }
}

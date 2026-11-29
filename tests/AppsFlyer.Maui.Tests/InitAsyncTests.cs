using System.Text.Json;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

[Collection(PlatformOverrideCollection.Name)]
public sealed class InitAsyncTests : IDisposable
{
    public InitAsyncTests() => RpcBridge.PlatformOverride = "android";

    public void Dispose() => RpcBridge.PlatformOverride = null;

    [Fact]
    public async Task Init_is_idempotent()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));

        await sdk.Init("test-dev-key");
        var afterFirst = transport.Requests.Count;
        Assert.Equal(2, afterFirst);

        await sdk.Init("test-dev-key");
        Assert.Equal(afterFirst, transport.Requests.Count);
    }

    [Fact]
    public async Task Init_mismatched_devKey_throws()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        await sdk.Init("first-key");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sdk.Init("other-key"));
        Assert.Contains("first Init wins", ex.Message, StringComparison.Ordinal);
        Assert.Equal(2, transport.Requests.Count);

        var exAppId = await Assert.ThrowsAsync<InvalidOperationException>(() => sdk.Init("first-key", "other-app"));
        Assert.Contains("first Init wins", exAppId.Message, StringComparison.Ordinal);
        Assert.Equal(2, transport.Requests.Count);
    }

    [Fact]
    public async Task Init_retries_after_failure()
    {
        var failInit = true;
        var transport = new FakeRpcTransport
        {
            DefaultHandler = (requestJson, _) =>
            {
                if (Field(requestJson, "method") == "init" && failInit)
                {
                    failInit = false;
                    return Task.FromResult(
                        $@"{{""id"":""{Field(requestJson, "id")}"",""error"":{{""code"":-32000,""message"":""boom""}}}}");
                }

                return FakeRpcTransport.EchoSuccess(requestJson);
            },
        };
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => sdk.Init("test-dev-key"));
        Assert.Equal(-32000, ex.Code);
        Assert.Equal("boom", ex.Message);

        await sdk.Init("test-dev-key");

        Assert.Equal(
            ["setPluginInfo", "init", "setPluginInfo", "init"],
            transport.Requests.Select(r => Field(r, "method")));
    }

    [Fact]
    public async Task Rpc_log_carries_request_id_on_success_and_failure()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0","result":{"success":true}}""");
        transport.EnqueueResponse("""{"id":"maui-1","error":{"code":-32000,"message":"boom"}}""");
        var logger = new CapturingLogger();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        sdk.Bridge.Logger = logger;

        await Assert.ThrowsAsync<AppsFlyerException>(() => sdk.Init("secret-dev-key"));

        var ids = transport.Requests.ConvertAll(r => Field(r, "id"));
        var messages = logger.Entries.ConvertAll(e => e.Message);
        Assert.Equal(2, messages.Count);
        Assert.Contains($"requestId={ids[0]} ", messages[0], StringComparison.Ordinal);
        Assert.Contains($"requestId={ids[1]} errorCode=-32000", messages[1], StringComparison.Ordinal);
        Assert.DoesNotContain(messages, m => m.Contains("secret-dev-key", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Init_requires_appId_on_ios()
    {
        RpcBridge.PlatformOverride = "ios";
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sdk.Init("test-dev-key"));
        Assert.Contains("appId", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Init_precancelled_token_returns_canceled_without_sending_rpcs()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => sdk.Init("test-dev-key", cancellationToken: cts.Token));
        Assert.Equal(cts.Token, ex.CancellationToken);
        Assert.Empty(transport.Requests);

        await sdk.Init("test-dev-key");

        Assert.Equal(
            ["setPluginInfo", "init"],
            transport.Requests.Select(r => Field(r, "method")));
    }

    [Fact]
    public async Task Init_caller_cancel_does_not_cancel_shared_work()
    {
        var initEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseInit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transport = new FakeRpcTransport
        {
            DefaultHandler = async (requestJson, ct) =>
            {
                if (Field(requestJson, "method") == "init")
                {
                    initEntered.TrySetResult();
                    await releaseInit.Task.WaitAsync(ct);
                }

                return await FakeRpcTransport.EchoSuccess(requestJson);
            },
        };
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        using var cts = new CancellationTokenSource();

        var first = sdk.Init("test-dev-key", cancellationToken: cts.Token);
        await initEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);

        var mismatch = await Assert.ThrowsAsync<InvalidOperationException>(() => sdk.Init("other-key"));
        Assert.Contains("first Init wins", mismatch.Message, StringComparison.Ordinal);

        var second = sdk.Init("test-dev-key");
        releaseInit.SetResult();
        await second;

        Assert.Equal(
            ["setPluginInfo", "init"],
            transport.Requests.Select(r => Field(r, "method")));
    }

    [Fact]
    public async Task Init_through_AndroidRpcExecutor_sends_setPluginInfo_then_init()
    {
        var executor = new AndroidRpcExecutor();
        var inner = new FakeRpcTransport();
        var outer = new FakeRpcTransport { DefaultHandler = (req, ct) => executor.ExecuteAsync(req, inner.ExecuteAsync, ct) };
        var sdk = new AppsFlyerSdk(new RpcBridge(outer));

        await sdk.Init("test-dev-key").WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(["setPluginInfo", "init"], inner.Requests.Select(r => Field(r, "method")));
    }

    [Fact]
    public async Task Lifecycle_rpcs_before_Init_run_in_order_after_Init_and_later_ones_run_at_once()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));

        var collect = sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("collectDataFromLauncherActivity"));
        var session = sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("logSession"));
        Assert.Empty(transport.Requests);

        await sdk.Init("test-dev-key").WaitAsync(TimeSpan.FromSeconds(5));
        await Task.WhenAll(collect, session).WaitAsync(TimeSpan.FromSeconds(5));
        await sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("collectDataFromLauncherActivity")).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(
            ["setPluginInfo", "init", "collectDataFromLauncherActivity", "logSession", "collectDataFromLauncherActivity"],
            transport.Requests.Select(r => Field(r, "method")));
    }

    [Fact]
    public async Task Failed_Init_leaves_pending_lifecycle_rpc_waiting_and_a_retry_releases_it()
    {
        var failInit = true;
        var transport = new FakeRpcTransport
        {
            DefaultHandler = (requestJson, _) =>
            {
                if (Field(requestJson, "method") == "init" && failInit)
                {
                    failInit = false;
                    return Task.FromResult(
                        $@"{{""id"":""{Field(requestJson, "id")}"",""error"":{{""code"":-32000,""message"":""boom""}}}}");
                }

                return FakeRpcTransport.EchoSuccess(requestJson);
            },
        };
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        var logger = new CapturingLogger();
        sdk.Bridge.Logger = logger;

        var pending = sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("collectDataFromLauncherActivity"));

        await Assert.ThrowsAsync<AppsFlyerException>(() => sdk.Init("test-dev-key"));

        // Not faulted, not run: the pending call observes the failure by staying queued.
        await Task.Delay(50);
        Assert.False(pending.IsCompleted);
        Assert.DoesNotContain(transport.Requests, r => Field(r, "method") == "collectDataFromLauncherActivity");
        Assert.Single(logger.Entries, e => e.Message.Contains("deferred until Init succeeds", StringComparison.Ordinal));

        await sdk.Init("test-dev-key");
        await pending.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(
            ["setPluginInfo", "init", "setPluginInfo", "init", "collectDataFromLauncherActivity"],
            transport.Requests.Select(r => Field(r, "method")));
    }

    [Fact]
    public async Task Throwing_lifecycle_action_faults_its_caller_and_later_actions_still_run()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        await sdk.Init("test-dev-key");

        var first = sdk.RunAfterInit(() => throw new InvalidOperationException("sync boom"));
        var second = sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("logSession"));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => first);
        Assert.Equal("sync boom", ex.Message);
        await second.WaitAsync(TimeSpan.FromSeconds(5));

        var faultedAsync = sdk.RunAfterInit(() => Task.FromException(new InvalidOperationException("async boom")));
        var third = sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("logSession"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => faultedAsync);
        await third.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(
            ["setPluginInfo", "init", "logSession", "logSession"],
            transport.Requests.Select(r => Field(r, "method")));
    }

    [Fact]
    public async Task Lifecycle_rpc_does_not_run_caller_code_under_the_init_gate()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        await sdk.Init("test-dev-key");

        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocked = sdk.RunAfterInit(async () =>
        {
            entered.SetResult();
            await release.Task;
        });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Same gate as RunAfterInit; must stay free while the action is still running.
        await sdk.Init("test-dev-key").WaitAsync(TimeSpan.FromSeconds(5));

        release.SetResult();
        await blocked.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Lifecycle_rpcs_before_Init_are_capped_and_the_overflow_is_dropped_with_one_warning()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        var logger = new CapturingLogger();
        sdk.Bridge.Logger = logger;

        var kept = Enumerable.Range(0, AppsFlyerSdk.MaxDeferredLifecycleCalls)
            .Select(_ => sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("logSession")))
            .ToArray();
        var dropped1 = sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("logSession"));
        var dropped2 = sdk.RunAfterInit(() => sdk.Bridge.InvokeAsync("logSession"));

        Assert.True(dropped1.IsCompletedSuccessfully);
        Assert.True(dropped2.IsCompletedSuccessfully);
        Assert.Single(logger.Entries, e => e.Message.Contains("dropped a lifecycle RPC", StringComparison.Ordinal));

        await sdk.Init("test-dev-key").WaitAsync(TimeSpan.FromSeconds(5));
        await Task.WhenAll(kept).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(
            2 + AppsFlyerSdk.MaxDeferredLifecycleCalls,
            transport.Requests.Count);
    }

    private static string? Field(string requestJson, string name) =>
        JsonElement.Parse(requestJson).GetProperty(name).GetString();
}

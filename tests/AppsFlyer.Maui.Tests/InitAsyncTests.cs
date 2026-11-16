using System.Text.Json;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

[Collection(PlatformOverrideCollection.Name)]
public sealed class InitAsyncTests
{
    [Fact]
    public async Task Init_is_idempotent()
    {
        var transport = new FakeRpcTransport();

        RpcBridge.PlatformOverride = "android";
        try
        {
            var sdk = new AppsFlyerSdk(new RpcBridge(transport));

            await sdk.Init("test-dev-key");
            var afterFirst = transport.Requests.Count;
            Assert.Equal(2, afterFirst); // setPluginInfo + init (no auto-register)

            await sdk.Init("test-dev-key");
            Assert.Equal(afterFirst, transport.Requests.Count);
        }
        finally
        {
            RpcBridge.PlatformOverride = null;
        }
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

        RpcBridge.PlatformOverride = "android";
        try
        {
            var sdk = new AppsFlyerSdk(new RpcBridge(transport));

            var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => sdk.Init("test-dev-key"));
            Assert.Equal(-32000, ex.Code);
            Assert.Equal("boom", ex.Message);

            await sdk.Init("test-dev-key");

            Assert.Equal(
                ["setPluginInfo", "init", "setPluginInfo", "init"],
                transport.Requests.Select(r => Field(r, "method")));
        }
        finally
        {
            RpcBridge.PlatformOverride = null;
        }
    }

    [Fact]
    public async Task Rpc_log_carries_request_id_on_success_and_failure()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0","result":{"success":true}}""");
        transport.EnqueueResponse("""{"id":"maui-1","error":{"code":-32000,"message":"boom"}}""");
        var logger = new CapturingLogger();

        RpcBridge.PlatformOverride = "android";
        try
        {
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
        finally
        {
            RpcBridge.PlatformOverride = null;
        }
    }

    [Fact]
    public async Task Init_requires_appId_on_ios()
    {
        var transport = new FakeRpcTransport();

        RpcBridge.PlatformOverride = "ios";
        try
        {
            var sdk = new AppsFlyerSdk(new RpcBridge(transport));
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sdk.Init("test-dev-key"));
            Assert.Contains("appId", ex.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(transport.Requests);
        }
        finally
        {
            RpcBridge.PlatformOverride = null;
        }
    }

    [Fact]
    public async Task Init_precancelled_token_returns_canceled_without_sending_rpcs()
    {
        var transport = new FakeRpcTransport();

        RpcBridge.PlatformOverride = "android";
        try
        {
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
        finally
        {
            RpcBridge.PlatformOverride = null;
        }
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

        RpcBridge.PlatformOverride = "android";
        try
        {
            var sdk = new AppsFlyerSdk(new RpcBridge(transport));
            using var cts = new CancellationTokenSource();

            var first = sdk.Init("test-dev-key", cancellationToken: cts.Token);
            await initEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => first);

            var second = sdk.Init("test-dev-key");
            releaseInit.SetResult();
            await second;

            Assert.Equal(
                ["setPluginInfo", "init"],
                transport.Requests.Select(r => Field(r, "method")));
        }
        finally
        {
            RpcBridge.PlatformOverride = null;
        }
    }

    private static string? Field(string requestJson, string name)
    {
        using var doc = JsonDocument.Parse(requestJson);
        return doc.RootElement.GetProperty(name).GetString();
    }
}

using System.Text.Json;
using AppsFlyer.Maui.Core;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class InitAsyncTests
{
    [Fact]
    public async Task Init_is_idempotent()
    {
        var transport = new FakeRpcTransport
        {
            DefaultHandler = (requestJson, _) =>
            {
                using var doc = JsonDocument.Parse(requestJson);
                var id = doc.RootElement.GetProperty("id").GetString();
                return Task.FromResult($@"{{""id"":""{id}"",""result"":{{""success"":true}}}}");
            },
        };

        RpcTransportFactory.Override = transport;
        RpcBridge.PlatformOverride = "android";
        try
        {
            var sdk = new AppsFlyerSdk();
            sdk.Configure(mainThreadDispatcher: null);

            await sdk.Init("test-dev-key");
            var afterFirst = transport.Requests.Count;
            Assert.Equal(2, afterFirst); // setPluginInfo + init (no auto-register)

            await sdk.Init("test-dev-key");
            Assert.Equal(afterFirst, transport.Requests.Count);
        }
        finally
        {
            RpcTransportFactory.Override = null;
            RpcBridge.PlatformOverride = null;
        }
    }

    [Fact]
    public async Task Init_requires_appId_on_ios()
    {
        var transport = new FakeRpcTransport
        {
            DefaultHandler = (requestJson, _) =>
            {
                using var doc = JsonDocument.Parse(requestJson);
                var id = doc.RootElement.GetProperty("id").GetString();
                return Task.FromResult($@"{{""id"":""{id}"",""result"":{{""success"":true}}}}");
            },
        };

        RpcTransportFactory.Override = transport;
        RpcBridge.PlatformOverride = "ios";
        try
        {
            var sdk = new AppsFlyerSdk();
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sdk.Init("test-dev-key"));
            Assert.Contains("appId", ex.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(transport.Requests);
        }
        finally
        {
            RpcTransportFactory.Override = null;
            RpcBridge.PlatformOverride = null;
        }
    }
}

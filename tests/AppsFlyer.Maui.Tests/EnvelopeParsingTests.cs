using AppsFlyer.Maui;
using AppsFlyer.Maui.Core;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class EnvelopeParsingTests
{
    [Fact]
    public async Task Success_returns_envelope()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0","result":{"success":true,"data":{"uid":"x"}}}""");
        var client = new RpcClient(transport);

        var envelope = await client.SendAsync("getAppsFlyerUID", "getAppsFlyerUID");

        Assert.Null(envelope.Error);
        Assert.NotNull(envelope.Result);
        Assert.True(envelope.Result!.Success);
    }

    [Fact]
    public async Task Protocol_error_throws_AppsFlyerException()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0","error":{"code":404,"message":"unknown method"}}""");
        var client = new RpcClient(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => client.SendAsync("nope", "nope"));

        Assert.Equal(AppsFlyerExceptionKind.Protocol, ex.Kind);
        Assert.Equal(404, ex.Code);
        Assert.Equal("unknown method", ex.Message);
    }

    [Fact]
    public async Task Sdk_failure_throws_AppsFlyerException()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse(
            """{"id":"maui-0","result":{"success":false,"message":"bad key","error":{"code":42,"message":"invalid"}}}""");
        var client = new RpcClient(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => client.SendAsync("init", "init"));

        Assert.Equal(AppsFlyerExceptionKind.Sdk, ex.Kind);
        Assert.Equal(42, ex.Code);
        Assert.Equal("bad key", ex.Message);
    }
}

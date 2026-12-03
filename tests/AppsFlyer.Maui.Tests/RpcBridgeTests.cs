using System.Text.Json;
using AppsFlyer.Maui;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary><see cref="RpcBridge.SendAsync"/>: request ids, envelope parsing, failure mapping, timeout, cancellation.</summary>
[Collection(PlatformOverrideCollection.Name)]
public sealed class RpcBridgeTests : IDisposable
{
    public void Dispose() => RpcBridge.PlatformOverride = null;

    [Fact]
    public async Task Success_returns_envelope()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0","result":{"success":true,"data":{"uid":"x"}}}""");
        var bridge = new RpcBridge(transport);

        var envelope = await bridge.SendAsync("getAppsFlyerUID", "getAppsFlyerUID");

        Assert.Null(envelope.Error);
        Assert.NotNull(envelope.Result);
        Assert.Equal(true, envelope.Result!.Success);
        Assert.Equal("x", envelope.Result.Data.GetProperty("uid").GetString());
    }

    [Fact]
    public async Task Result_omitting_success_is_treated_as_success()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0","result":{"data":{"uid":"x"}}}""");
        var bridge = new RpcBridge(transport);

        var envelope = await bridge.SendAsync("getAppsFlyerUID", "getAppsFlyerUID");

        Assert.Null(envelope.Error);
        Assert.NotNull(envelope.Result);
        Assert.Null(envelope.Result!.Success);
        Assert.Equal("x", envelope.Result.Data.GetProperty("uid").GetString());
    }

    [Fact]
    public async Task Request_ids_count_up_from_maui_0()
    {
        var transport = new FakeRpcTransport();
        var bridge = new RpcBridge(transport);

        await bridge.SendAsync("start", "start");
        await bridge.SendAsync("stop", "stop");

        Assert.Contains("\"id\":\"maui-0\"", transport.Requests[0], StringComparison.Ordinal);
        Assert.Contains("\"id\":\"maui-1\"", transport.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Protocol_error_throws_AppsFlyerException()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0","error":{"code":404,"message":"unknown method"}}""");
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("nope", "nope"));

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
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("init", "init"));

        Assert.Equal(AppsFlyerExceptionKind.Sdk, ex.Kind);
        Assert.Equal(42, ex.Code);
        Assert.Equal("bad key", ex.Message);
    }

    [Fact]
    public async Task Android_sdk_error_fixture_maps_to_AppsFlyerException()
    {
        var json = File.ReadAllText(Path.Combine(RpcCodegenHarness.RepoRoot, "tests", "contract", "android-sdk-error.json"));
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse(json);
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("start", "start"));

        Assert.Equal(AppsFlyerExceptionKind.Sdk, ex.Kind);
        Assert.Equal(40, ex.Code);
        Assert.Equal("start completed with error", ex.Message);
    }

    [Fact]
    public async Task Ios_flat_errorCode_maps_to_AppsFlyerException()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse(
            """{"id":"maui-0","result":{"success":false,"errorCode":11,"message":"logEvent completed with error"}}""");
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("logEvent", "logEvent"));

        Assert.Equal(AppsFlyerExceptionKind.Sdk, ex.Kind);
        Assert.Equal(11, ex.Code);
        Assert.Equal("logEvent completed with error", ex.Message);
    }

    [Fact]
    public async Task Ios_flat_string_errorCode_maps_to_AppsFlyerException()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse(
            """{"id":"maui-0","result":{"success":false,"errorCode":"11","message":"logEvent completed with error"}}""");
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("logEvent", "logEvent"));

        Assert.Equal(AppsFlyerExceptionKind.Sdk, ex.Kind);
        Assert.Equal(11, ex.Code);
        Assert.Equal("logEvent completed with error", ex.Message);
    }

    [Fact]
    public async Task Sdk_failure_with_error_code_and_no_message_uses_fallback_message()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"result":{"success":false,"error":{"code":40}}}""");
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("start", "start"));

        Assert.Equal(AppsFlyerExceptionKind.Sdk, ex.Kind);
        Assert.Equal(40, ex.Code);
        Assert.Equal("RPC SDK call 'start' failed.", ex.Message);
    }

    [Theory]
    [InlineData("""{"result":{"success":false,"error":"bad key"}}""", "bad key")]
    [InlineData("""{"result":{"success":false,"errorType":"sdk_error"}}""", "sdk_error")]
    [InlineData("""{"result":{"success":false}}""", "RPC SDK call 'logEvent' failed.")]
    [InlineData("""{"result":{"success":false,"message":"boom","error":{"code":"40"}}}""", "boom")]
    public async Task Sdk_failure_without_int_code_maps_message_and_null_code(string response, string expectedMessage)
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse(response);
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("logEvent", "logEvent"));

        Assert.Equal(AppsFlyerExceptionKind.Sdk, ex.Kind);
        Assert.Null(ex.Code);
        Assert.Equal(expectedMessage, ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("{not json")]
    public async Task Unparseable_response_throws_protocol_AppsFlyerException(string response)
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse(response);
        var bridge = new RpcBridge(transport);

        var ex = await Assert.ThrowsAsync<AppsFlyerException>(() => bridge.SendAsync("start", "start"));

        Assert.Equal(AppsFlyerExceptionKind.Protocol, ex.Kind);
        Assert.Null(ex.Code);
        Assert.Contains("'start'", ex.Message, StringComparison.Ordinal);
        Assert.Contains("maui-0", ex.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<JsonException>(ex.InnerException);
    }

    [Fact]
    public async Task Envelope_without_result_or_error_is_returned_as_success()
    {
        var transport = new FakeRpcTransport();
        transport.EnqueueResponse("""{"id":"maui-0"}""");
        var bridge = new RpcBridge(transport);

        var envelope = await bridge.SendAsync("stop", "stop");

        Assert.Null(envelope.Result);
        Assert.Null(envelope.Error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Caller_cancellation_throws_OperationCanceledException_not_timeout(bool cancelBeforeSend)
    {
        var bridge = new RpcBridge(new FakeRpcTransport { DefaultHandler = HangUntilCanceled });
        using var cts = new CancellationTokenSource();
        if (cancelBeforeSend)
            cts.Cancel();

        var send = bridge.SendAsync("start", "start", cancellationToken: cts.Token);
        cts.Cancel();

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => send);
        Assert.Equal(cts.Token, ex.CancellationToken);
    }

    [Fact]
    public async Task Hanging_transport_without_caller_cancellation_throws_TimeoutException()
    {
        var bridge = new RpcBridge(
            new FakeRpcTransport { DefaultHandler = HangUntilCanceled },
            TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAsync<TimeoutException>(() => bridge.SendAsync("start", "start"));
    }

    [Fact]
    public async Task Null_wire_name_throws_PlatformNotSupportedException_without_calling_transport()
    {
        var transport = new FakeRpcTransport();
        var bridge = new RpcBridge(transport);

        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => bridge.SendAsync("setSharingFilter", null));

        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task Unsupported_platform_facade_calls_throw_PlatformNotSupportedException_without_calling_transport()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));

#pragma warning disable CA1416 // net10.0 test host; PlatformOverride selects wire platform
        RpcBridge.PlatformOverride = "ios";
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => sdk.Android.LogSession());

        RpcBridge.PlatformOverride = "android";
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => sdk.iOS.SetDisableSKAdNetwork(true));
#pragma warning restore CA1416

        RpcBridge.PlatformOverride = "unsupported";
        await Assert.ThrowsAsync<PlatformNotSupportedException>(() => sdk.Start());

        Assert.Empty(transport.Requests);
    }

    [Fact]
    public async Task InvokeAsync_with_empty_mappings_drops_unmapped_parameters()
    {
        var transport = new FakeRpcTransport();
        var bridge = new RpcBridge(transport);
        RpcBridge.PlatformOverride = "android";

        await bridge.InvokeAsync("clearUserPii", RpcJson.Object(("unmapped", "x")));

        Assert.Contains("\"params\":{}", Assert.Single(transport.Requests), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bridge_without_native_transport_constructs_and_fails_calls_with_PlatformNotSupportedException()
    {
        var bridge = new RpcBridge();

        var ex = await Assert.ThrowsAsync<PlatformNotSupportedException>(() => bridge.SendAsync("start", "start"));

        Assert.Equal(
            "AppsFlyer.Maui supports Android and iOS only. Windows and Mac Catalyst are not supported.",
            ex.Message);
    }

    private static async Task<string> HangUntilCanceled(string _, CancellationToken ct)
    {
        await Task.Delay(Timeout.Infinite, ct);
        return "{}";
    }
}

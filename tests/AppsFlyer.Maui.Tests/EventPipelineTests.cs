using AppsFlyer.Maui;
using AppsFlyer.Maui.Internal;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>Native event JSON through <see cref="RpcBridge"/> routing to <see cref="AppsFlyerSdk"/> events: names, replay, handler isolation.</summary>
public sealed class EventPipelineTests
{
    private const string ConversionJson = """{"event":"onConversionDataSuccess","data":{"af_status":"secret-status"}}""";

    [Fact]
    public void Known_native_names_map_to_public_callbacks()
    {
        var bridge = new RpcBridge();
        ConversionDataEventArgs? conversion = null;
        ConversionDataFailedEventArgs? fail = null;
        var deepLinks = 0;
        SessionReadyEventArgs? ready = null;

        bridge.ConversionDataSuccess = e => conversion = e;
        bridge.ConversionDataFail = e => fail = e;
        bridge.DeepLinkReceived = _ => deepLinks++;
        bridge.SessionReady = e => ready = e;

        bridge.HandleNativeEventJson("""{"event":"onConversionDataSuccess","data":{"af_status":"Organic"}}""");
        bridge.HandleNativeEventJson("""{"event":"onConversionDataFail","data":{"error":"timeout","code":7}}""");
        bridge.HandleNativeEventJson("""{"event":"onDeepLinking","data":{"status":"FOUND"}}""");
        bridge.HandleNativeEventJson("""{"event":"onDeepLinkReceived","data":{"status":"FOUND"}}""");
        bridge.HandleNativeEventJson("""{"event":"onSessionReady"}""");

        Assert.NotNull(conversion);
        Assert.Equal("Organic", conversion!.Data["af_status"].GetString());
        Assert.Equal("timeout", fail!.Error);
        Assert.Equal(7, fail.Code);
        Assert.Equal(2, deepLinks);
        Assert.NotNull(ready);
    }

    [Fact]
    public void Unknown_native_names_are_dropped()
    {
        var bridge = new RpcBridge();
        var raised = false;
        bridge.ConversionDataSuccess = _ => raised = true;

        bridge.HandleNativeEventJson("""{"event":"totallyUnknownEvent","data":{}}""");
        bridge.HandleNativeEventJson("""{"notAnEvent":true}""");
        bridge.HandleNativeEventJson("not-json");
        Assert.Null(Record.Exception(() =>
        {
            bridge.HandleNativeEventJson(null!);
            bridge.HandleNativeEventJson("");
            bridge.HandleNativeEventJson("   ");
        }));

        Assert.False(raised);
    }

    [Fact]
    public void Unknown_or_malformed_native_events_log_a_warning_without_payload()
    {
        var bridge = new RpcBridge();
        var logger = new CapturingLogger();
        bridge.Logger = logger;

        bridge.HandleNativeEventJson("""{"event":"totallyUnknownEvent","data":{"af_status":"secret-status"}}""");
        bridge.HandleNativeEventJson("""{"event":"onConversionDataSuccess","data":{"af_status":"secret-status",""");

        Assert.Equal(2, logger.Entries.Count);
        Assert.All(logger.Entries, entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Null(entry.Exception);
            Assert.DoesNotContain("secret-status", entry.Message, StringComparison.Ordinal);
        });
        Assert.Contains("totallyUnknownEvent", logger.Entries[0].Message, StringComparison.Ordinal);
        Assert.Contains("malformed", logger.Entries[1].Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"notAnEvent":"secret-status"}""")]
    [InlineData("""{"event":123,"data":{"af_status":"secret-status"}}""")]
    [InlineData("""["secret-status"]""")]
    public void Native_events_without_string_event_name_log_a_warning_without_payload(string json)
    {
        var bridge = new RpcBridge();
        var logger = new CapturingLogger();
        bridge.Logger = logger;

        bridge.HandleNativeEventJson(json);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Null(entry.Exception);
        Assert.Contains("without a string 'event'", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-status", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unexpected_exception_in_native_event_logs_type_only_without_escaping()
    {
        var bridge = new RpcBridge();
        var logger = new CapturingLogger();
        bridge.Logger = logger;
        bridge.ConversionDataSuccess = _ => throw new InvalidOperationException("secret-boom");

        Assert.Null(Record.Exception(() => bridge.HandleNativeEventJson(ConversionJson)));

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Null(entry.Exception);
        Assert.Contains(nameof(InvalidOperationException), entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-boom", entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-status", entry.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Transport_events_reach_sdk_subscribers()
    {
        var transport = new FakeRpcTransport();
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));
        string? status = null;
        sdk.ConversionDataReceived += (_, e) => status = e.Data["af_status"].GetString();

        transport.RaiseEvent(ConversionJson);

        Assert.Equal("secret-status", status);
    }

    [Fact]
    public void Replay_runs_inline_before_later_live_event()
    {
        var sdk = new AppsFlyerSdk();
        var received = new List<string?>();

        sdk.Bridge.HandleNativeEventJson("""{"event":"onConversionDataSuccess","data":{"af_status":"replayed"}}""");
        sdk.ConversionDataReceived += (_, e) => received.Add(e.Data["af_status"].GetString());
        sdk.Bridge.HandleNativeEventJson("""{"event":"onConversionDataSuccess","data":{"af_status":"live"}}""");

        Assert.Equal(["replayed", "live"], received);
    }

    [Fact]
    public void Throwing_handler_does_not_stop_later_handlers_or_escape()
    {
        var sdk = new AppsFlyerSdk();
        var logger = new CapturingLogger();
        sdk.Bridge.Logger = logger;
        string? second = null;
        sdk.ConversionDataReceived += (_, _) => throw new InvalidOperationException("app bug");
        sdk.ConversionDataReceived += (_, e) => second = e.Data["af_status"].GetString();

        Assert.Null(Record.Exception(() => sdk.Bridge.HandleNativeEventJson(ConversionJson)));

        Assert.Equal("secret-status", second);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.IsType<InvalidOperationException>(entry.Exception);
        Assert.Contains(nameof(ConversionDataEventArgs), entry.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-status", entry.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"event":"onConversionDataSuccess","data":"oops"}""")]
    [InlineData("""{"event":"onConversionDataSuccess","data":null}""")]
    [InlineData("""{"event":"onConversionDataSuccess","data":[1]}""")]
    [InlineData("""{"event":"onConversionDataSuccess"}""")]
    public void Non_object_conversion_data_raises_empty_dictionary(string json)
    {
        var sdk = new AppsFlyerSdk();
        ConversionDataEventArgs? received = null;
        sdk.ConversionDataReceived += (_, e) => received = e;

        sdk.Bridge.HandleNativeEventJson(json);

        Assert.NotNull(received);
        Assert.Empty(received!.Data);
    }

    [Theory]
    [InlineData("""{"event":"onConversionDataFail","data":"oops"}""")]
    [InlineData("""{"event":"onConversionDataFail","data":null}""")]
    [InlineData("""{"event":"onConversionDataFail","data":[1]}""")]
    [InlineData("""{"event":"onConversionDataFail"}""")]
    public void Non_object_conversion_failure_raises_null_fields(string json)
    {
        var sdk = new AppsFlyerSdk();
        ConversionDataFailedEventArgs? received = null;
        sdk.ConversionDataFailed += (_, e) => received = e;

        sdk.Bridge.HandleNativeEventJson(json);

        Assert.NotNull(received);
        Assert.Null(received!.Error);
        Assert.Null(received.Message);
        Assert.Null(received.Code);
    }

    [Theory]
    [InlineData("""{"event":"onSessionReady","data":"oops"}""")]
    [InlineData("""{"event":"onSessionReady","data":null}""")]
    [InlineData("""{"event":"onSessionReady","data":[1]}""")]
    [InlineData("""{"event":"onSessionReady","data":{"x":1}}""")]
    [InlineData("""{"event":"onSessionReady"}""")]
    public void Session_ready_is_raised_for_any_data(string json)
    {
        var sdk = new AppsFlyerSdk();
        var raised = 0;
        sdk.SessionReady += (_, _) => raised++;

        sdk.Bridge.HandleNativeEventJson(json);

        Assert.Equal(1, raised);
    }

    [Fact]
    public void First_subscriber_gets_the_last_missed_payload_once()
    {
        var sdk = new AppsFlyerSdk();
        sdk.Bridge.HandleNativeEventJson("""{"event":"onConversionDataSuccess","data":{"af_status":"Organic"}}""");
        sdk.Bridge.HandleNativeEventJson("""{"event":"onConversionDataSuccess","data":{"af_status":"Non-organic"}}""");

        var first = new List<string?>();
        var second = new List<string?>();
        sdk.ConversionDataReceived += (_, e) => first.Add(e.Data["af_status"].GetString());
        sdk.ConversionDataReceived += (_, e) => second.Add(e.Data["af_status"].GetString());

        Assert.Equal(["Non-organic"], first);
        Assert.Empty(second);
    }

    [Fact]
    public void Payload_delivered_live_is_not_replayed()
    {
        var sdk = new AppsFlyerSdk();
        var live = 0;
        EventHandler<SessionReadyEventArgs> handler = (_, _) => live++;
        sdk.SessionReady += handler;
        sdk.Bridge.HandleNativeEventJson("""{"event":"onSessionReady"}""");
        sdk.SessionReady -= handler;

        var late = 0;
        sdk.SessionReady += (_, _) => late++;

        Assert.Equal(1, live);
        Assert.Equal(0, late);
    }

    [Fact]
    public void Each_event_type_replays_independently()
    {
        var sdk = new AppsFlyerSdk();
        sdk.Bridge.HandleNativeEventJson("""{"event":"onConversionDataFail","data":{"error":"timeout","code":7}}""");
        sdk.Bridge.HandleNativeEventJson("""{"event":"onDeepLinking","data":{"status":"FOUND"}}""");

        string? error = null;
        DeepLinkEventArgs? deepLink = null;
        var conversion = false;
        sdk.ConversionDataFailed += (_, e) => error = e.Error;
        sdk.DeepLinkReceived += (_, e) => deepLink = e;
        sdk.ConversionDataReceived += (_, _) => conversion = true;

        Assert.Equal("timeout", error);
        Assert.NotNull(deepLink);
        Assert.False(conversion);
    }
}

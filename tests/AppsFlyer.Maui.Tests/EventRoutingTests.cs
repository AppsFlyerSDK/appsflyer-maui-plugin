using AppsFlyer.Maui;
using AppsFlyer.Maui.Core;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class EventRoutingTests
{
    [Fact]
    public void Known_native_names_map_to_public_callbacks()
    {
        var router = new EventRouter();
        ConversionDataEventArgs? conversion = null;
        ConversionDataFailedEventArgs? fail = null;
        DeepLinkEventArgs? deepLink = null;
        SessionReadyEventArgs? ready = null;

        router.ConversionDataSuccess = e => conversion = e;
        router.ConversionDataFail = e => fail = e;
        router.DeepLinkReceived = e => deepLink = e;
        router.SessionReady = e => ready = e;

        router.HandleNativeEventJson("""{"event":"onConversionDataSuccess","data":{"af_status":"Organic"}}""");
        router.HandleNativeEventJson("""{"event":"onConversionDataFail","data":{"error":"timeout","code":7}}""");
        router.HandleNativeEventJson("""{"event":"onDeepLinking","data":{"status":"FOUND"}}""");
        router.HandleNativeEventJson("""{"event":"onDeepLinkReceived","data":{"status":"FOUND"}}""");
        router.HandleNativeEventJson("""{"event":"onSessionReady"}""");

        Assert.NotNull(conversion);
        Assert.Equal("Organic", conversion!.Data["af_status"].GetString());
        Assert.Equal("timeout", fail!.Error);
        Assert.Equal(7, fail.Code);
        Assert.NotNull(deepLink);
        Assert.NotNull(ready);
    }

    [Fact]
    public void Unknown_native_names_are_dropped()
    {
        var router = new EventRouter();
        var raised = false;
        router.ConversionDataSuccess = _ => raised = true;

        router.HandleNativeEventJson("""{"event":"totallyUnknownEvent","data":{}}""");
        router.HandleNativeEventJson("""{"notAnEvent":true}""");
        router.HandleNativeEventJson("not-json");

        Assert.False(raised);
    }
}

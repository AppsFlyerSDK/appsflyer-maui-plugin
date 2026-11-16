using System.Text.Json;
using AppsFlyer.Maui;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class DeepLinkParsingTests
{
    [Theory]
    [InlineData("""{"status":"found"}""", DeepLinkStatus.Found)]
    [InlineData("""{"status":"FOUND"}""", DeepLinkStatus.Found)]
    [InlineData("""{"status":"Found"}""", DeepLinkStatus.Found)]
    [InlineData("""{"status":"notfound"}""", DeepLinkStatus.NotFound)]
    [InlineData("""{"status":"NOT_FOUND"}""", DeepLinkStatus.NotFound)]
    [InlineData("""{"status":"not_found"}""", DeepLinkStatus.NotFound)]
    [InlineData("""{"status":"NotFound"}""", DeepLinkStatus.NotFound)]
    [InlineData("""{"status":"failure"}""", DeepLinkStatus.Failure)]
    [InlineData("""{"status":"FAILURE"}""", DeepLinkStatus.Failure)]
    [InlineData("""{"status":"error"}""", DeepLinkStatus.Failure)]
    [InlineData("""{"status":"pending"}""", DeepLinkStatus.Failure)]
    [InlineData("""{"status":""}""", DeepLinkStatus.Failure)]
    [InlineData("{}", DeepLinkStatus.Failure)]
    [InlineData("""{"status":1}""", DeepLinkStatus.Failure)]
    [InlineData("""{"status":null}""", DeepLinkStatus.Failure)]
    public void Status_spellings_map_to_DeepLinkStatus(string json, DeepLinkStatus expected)
    {
        Assert.Equal(expected, Parse(json).Status);
    }

    [Theory]
    [InlineData("""{"status":"ERROR","error":"timeout"}""", "timeout")]
    [InlineData("""{"status":"ERROR","error":42}""", "42")]
    [InlineData("""{"status":"ERROR","error":null}""", null)]
    [InlineData("""{"status":"FOUND"}""", null)]
    public void Error_field_is_captured(string json, string? expected)
    {
        Assert.Equal(expected, Parse(json).Error);
    }

    [Fact]
    public void DeepLink_object_ios_populates_ClickEvent()
    {
        var link = Parse("""{"status":"FOUND","deepLink":{"deep_link_value":"shoes","campaign":"summer"}}""");

        Assert.Equal(DeepLinkStatus.Found, link.Status);
        Assert.Equal("shoes", link.ClickEvent!["deep_link_value"].GetString());
        Assert.Equal("summer", link.ClickEvent["campaign"].GetString());
    }

    [Fact]
    public void DeepLink_json_string_android_is_parsed_into_ClickEvent()
    {
        var link = Parse("""{"status":"FOUND","deepLink":"{\"deep_link_value\":\"shoes\",\"deep_link_sub1\":\"red\"}"}""");

        Assert.Equal("shoes", link.ClickEvent!["deep_link_value"].GetString());
        Assert.Equal("red", link.ClickEvent["deep_link_sub1"].GetString());
    }

    [Fact]
    public void ClickEvent_alias_is_used_when_deepLink_absent()
    {
        var link = Parse("""{"status":"FOUND","clickEvent":{"deep_link_value":"hats"}}""");

        Assert.Equal("hats", link.ClickEvent!["deep_link_value"].GetString());
    }

    [Fact]
    public void DeepLink_wins_over_clickEvent_when_both_present()
    {
        var link = Parse("""{"status":"FOUND","deepLink":{"deep_link_value":"shoes"},"clickEvent":{"deep_link_value":"hats"}}""");

        Assert.Equal("shoes", link.ClickEvent!["deep_link_value"].GetString());
    }

    [Fact]
    public void Top_level_is_deferred_is_copied_into_ClickEvent()
    {
        var link = Parse("""{"status":"FOUND","deepLink":{"deep_link_value":"shoes"},"is_deferred":true}""");

        Assert.True(link.ClickEvent!["is_deferred"].GetBoolean());
    }

    [Fact]
    public void Inner_is_deferred_is_not_overwritten_by_top_level()
    {
        var link = Parse("""{"status":"FOUND","deepLink":{"is_deferred":false},"is_deferred":true}""");

        Assert.False(link.ClickEvent!["is_deferred"].GetBoolean());
    }

    [Theory]
    [InlineData("""{"status":"FOUND","deepLink":"{not json"}""")]
    [InlineData("""{"status":"FOUND","deepLink":""}""")]
    [InlineData("""{"status":"FOUND","deepLink":"   "}""")]
    [InlineData("""{"status":"FOUND","deepLink":"[1,2]"}""")]
    [InlineData("""{"status":"FOUND","deepLink":"\"x\""}""")]
    [InlineData("""{"status":"FOUND","deepLink":null}""")]
    [InlineData("""{"status":"FOUND","deepLink":42}""")]
    public void Unusable_deepLink_yields_null_ClickEvent(string json)
    {
        var link = Parse(json);

        Assert.Equal(DeepLinkStatus.Found, link.Status);
        Assert.Null(link.ClickEvent);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("[1,2]")]
    [InlineData("\"FOUND\"")]
    [InlineData("42")]
    public void Non_object_data_is_Failure_without_throwing(string json)
    {
        AssertEmptyFailure(Parse(json));
    }

    [Fact]
    public void Undefined_data_is_Failure_without_throwing()
    {
        AssertEmptyFailure(DeepLink.ParseEventData(default));
    }

    [Theory]
    [InlineData("""{"event":"onDeepLinking","data":null}""")]
    [InlineData("""{"event":"onDeepLinkReceived"}""")]
    public void Router_delivers_Failure_for_null_or_missing_data(string eventJson)
    {
        var bridge = new RpcBridge();
        DeepLinkEventArgs? received = null;
        bridge.DeepLinkReceived = e => received = e;

        bridge.HandleNativeEventJson(eventJson);

        AssertEmptyFailure(received!.DeepLink);
    }

    private static void AssertEmptyFailure(DeepLink link)
    {
        Assert.Equal(DeepLinkStatus.Failure, link.Status);
        Assert.Null(link.Error);
        Assert.Null(link.ClickEvent);
    }

    private static DeepLink Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return DeepLink.ParseEventData(doc.RootElement);
    }
}

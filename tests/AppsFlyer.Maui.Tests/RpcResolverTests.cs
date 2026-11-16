using System.Text.Json.Nodes;
using AppsFlyer.Maui.Internal;
using AppsFlyer.Maui.Generated;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>Parity checks for <see cref="RpcResolver.ApplyMappings"/> vs js-core applyMappings.</summary>
public sealed class RpcResolverTests
{
    [Fact]
    public void EnableDebug_remaps_enabled_to_isDebug()
    {
        var android = RpcMap.Methods["enableDebug"].Android!;
        var result = RpcResolver.ApplyMappings(Json("""{"enabled":true}"""), android.Mappings);

        Assert.Equal("isDebug", android.WireName);
        Assert.True(result["isDebug"]!.GetValue<bool>());
        Assert.False(result.ContainsKey("enabled"));
    }

    [Fact]
    public void SetLogLevel_android_applies_androidLogLevel_transform()
    {
        var mappings = RpcMap.Methods["setLogLevel"].Android!.Mappings;
        var result = RpcResolver.ApplyMappings(Json("""{"logLevel":"verbose"}"""), mappings);
        Assert.Equal("VERBOSE", result["logLevel"]!.GetValue<string>());
    }

    [Fact]
    public void LogAdRevenue_android_applies_mediationNetwork_valueMap()
    {
        var mappings = RpcMap.Methods["logAdRevenue"].Android!.Mappings;
        var result = RpcResolver.ApplyMappings(
            Json("""{"monetizationNetwork":"admob","mediationNetwork":"applovinMax","currencyIso4217Code":"USD"}"""),
            mappings);

        Assert.Equal("applovin_max", result["mediationNetwork"]!.GetValue<string>());
        Assert.Equal("admob", result["monetizationNetwork"]!.GetValue<string>());
    }

    [Fact]
    public void ForPlatform_returns_null_for_unsupported_platform_or_missing_method()
    {
        // setLogLevel is Android-only in schema; iOS entry is null → ForPlatform returns null (no throw).
        Assert.Null(RpcMap.ForPlatform("setLogLevel", "ios"));
        Assert.Null(RpcMap.ForPlatform("handleLaunchOptions", "android"));
        Assert.Null(RpcMap.ForPlatform("definitelyNotAMethod", "android"));
        Assert.NotNull(RpcMap.ForPlatform("setLogLevel", "android"));
    }

    [Theory]
    [InlineData("oneTimePurchase", "one_time_purchase")]
    [InlineData("subscription", "subscription")]
    [InlineData("one_time_purchase", "one_time_purchase")]
    public void AndroidPurchaseType_transform(string input, string expected)
    {
        var result = RpcResolver.ApplyMappings(
            new JsonObject { ["purchaseType"] = input },
            Map("/purchaseType", new RpcMap.MappingSpec("purchaseType", Transform: "androidPurchaseType")));

        Assert.Equal(expected, result["purchaseType"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("custom_mediation", "custom")]
    [InlineData("direct_monetization_network", "directmonetization")]
    [InlineData("CUSTOM_MEDIATION", "custom")]
    [InlineData("applovin_max", "applovin_max")]
    public void IosMediationNetwork_transform(string input, string expected)
    {
        var result = RpcResolver.ApplyMappings(
            new JsonObject { ["mediationNetwork"] = input },
            Map("/mediationNetwork", new RpcMap.MappingSpec("mediationNetwork", Transform: "iosMediationNetwork")));

        Assert.Equal(expected, result["mediationNetwork"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("customMediation", "custom")]
    [InlineData("directMonetizationNetwork", "directmonetization")]
    [InlineData("applovinMax", "applovin_max")]
    [InlineData("custom_mediation", "custom")]
    public void LogAdRevenue_ios_maps_mediationNetwork(string input, string expected)
    {
        var mappings = RpcMap.Methods["logAdRevenue"].Ios!.Mappings;
        var source = Json("""{"monetizationNetwork":"admob","currencyIso4217Code":"USD","revenue":0.42}""");
        source["mediationNetwork"] = input;

        var result = RpcResolver.ApplyMappings(source, mappings);

        Assert.Equal(expected, result["mediationNetwork"]!.GetValue<string>());
        Assert.Equal("admob", result["monetizationNetwork"]!.GetValue<string>());
        Assert.Equal("USD", result["currencyIso4217Code"]!.GetValue<string>());
        Assert.Equal(0.42, result["revenue"]!.GetValue<double>());
    }

    [Theory]
    [InlineData("oneTimePurchase", "from_value_map")]
    [InlineData("subscriptionLegacy", "subscriptionLegacy")]
    public void ValueMap_wins_over_transform_when_value_is_mapped(string input, string expected)
    {
        var spec = new RpcMap.MappingSpec(
            "purchaseType",
            Transform: "androidPurchaseType",
            ValueMap: new Dictionary<string, string> { ["oneTimePurchase"] = "from_value_map" });

        var result = RpcResolver.ApplyMappings(new JsonObject { ["purchaseType"] = input }, Map("/purchaseType", spec));

        Assert.Equal(expected, result["purchaseType"]!.GetValue<string>());
    }

    [Fact]
    public void Transform_applies_when_value_not_in_valueMap()
    {
        var spec = new RpcMap.MappingSpec(
            "purchaseType",
            Transform: "androidPurchaseType",
            ValueMap: new Dictionary<string, string> { ["subscription"] = "sub" });

        var result = RpcResolver.ApplyMappings(new JsonObject { ["purchaseType"] = "oneTimePurchase" }, Map("/purchaseType", spec));

        Assert.Equal("one_time_purchase", result["purchaseType"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("androidLogLevel")]
    [InlineData("androidPurchaseType")]
    [InlineData("iosMediationNetwork")]
    public void Non_string_value_with_transform_passes_through(string transform)
    {
        var result = RpcResolver.ApplyMappings(
            Json("""{"n":5,"b":true}"""),
            new Dictionary<string, RpcMap.MappingSpec>
            {
                ["/n"] = new("n", Transform: transform),
                ["/b"] = new("b", Transform: transform),
            });

        Assert.Equal(5, result["n"]!.GetValue<int>());
        Assert.True(result["b"]!.GetValue<bool>());
    }

    // Intentional: ValueMap is applied first; unknown Transform names pass the string through
    // (e.g. androidMediationNetwork relies on ValueMap, with pass-through on miss).
    [Fact]
    public void Unknown_transform_passes_value_through_after_valueMap()
    {
        var result = RpcResolver.ApplyMappings(
            new JsonObject { ["v"] = "verbose" },
            Map("/v", new RpcMap.MappingSpec("v", Transform: "noSuchTransform")));

        Assert.Equal("verbose", result["v"]!.GetValue<string>());
    }

    [Fact]
    public void ValueMap_miss_leaves_value_unchanged()
    {
        var result = RpcResolver.ApplyMappings(
            new JsonObject { ["network"] = "yandex" },
            Map("/network", new RpcMap.MappingSpec("network", ValueMap: new Dictionary<string, string> { ["applovinMax"] = "applovin_max" })));

        Assert.Equal("yandex", result["network"]!.GetValue<string>());
    }

    [Fact]
    public void Deep_target_pointer_creates_nested_objects()
    {
        var result = RpcResolver.ApplyMappings(
            new JsonObject { ["x"] = "leaf" },
            Map("/a/b/c", new RpcMap.MappingSpec("x")));

        Assert.True(JsonNode.DeepEquals(Json("""{"a":{"b":{"c":"leaf"}}}"""), result));
    }

    [Fact]
    public void Target_pointers_sharing_a_prefix_merge_into_one_object()
    {
        var result = RpcResolver.ApplyMappings(
            Json("""{"id":"p-1","type":"subscription"}"""),
            new Dictionary<string, RpcMap.MappingSpec>
            {
                ["/purchase/id"] = new("id"),
                ["/purchase/type"] = new("type"),
            });

        Assert.True(JsonNode.DeepEquals(Json("""{"purchase":{"id":"p-1","type":"subscription"}}"""), result));
    }

    [Theory]
    [InlineData("""{"purchase":"not-an-object"}""")]
    [InlineData("""{"purchase":["productId"]}""")]
    [InlineData("""{"purchase":{}}""")]
    [InlineData("""{"purchase":{"productId":null}}""")]
    [InlineData("{}")]
    [InlineData("""{"purchase":null}""")]
    public void Unresolvable_or_null_source_values_are_skipped(string json)
    {
        var result = RpcResolver.ApplyMappings(
            Json(json),
            Map("/productId", new RpcMap.MappingSpec("purchase", Path: "/productId")));

        Assert.Empty(result);
    }

    [Fact]
    public void Missing_or_null_top_level_property_is_skipped_not_written_as_null()
    {
        var result = RpcResolver.ApplyMappings(
            Json("""{"present":"yes","nothing":null}"""),
            new Dictionary<string, RpcMap.MappingSpec>
            {
                ["/present"] = new("present"),
                ["/nothing"] = new("nothing"),
                ["/absent"] = new("absent"),
            });

        Assert.True(JsonNode.DeepEquals(Json("""{"present":"yes"}"""), result));
    }

    [Fact]
    public void Output_values_are_deep_clones_of_source()
    {
        var source = Json("""{"additionalParameters":{"level":"5"},"purchase":{"productId":"gems"}}""");
        var result = RpcResolver.ApplyMappings(
            source,
            new Dictionary<string, RpcMap.MappingSpec>
            {
                ["/additionalParameters"] = new("additionalParameters"),
                ["/productId"] = new("purchase", Path: "/productId"),
            });

        result["additionalParameters"]!["level"] = "99";
        result["productId"] = "changed";

        Assert.Equal("5", source["additionalParameters"]!["level"]!.GetValue<string>());
        Assert.Equal("gems", source["purchase"]!["productId"]!.GetValue<string>());
    }

    private static Dictionary<string, RpcMap.MappingSpec> Map(string target, RpcMap.MappingSpec spec) =>
        new() { [target] = spec };

    private static JsonObject Json(string raw) => JsonNode.Parse(raw)!.AsObject();
}

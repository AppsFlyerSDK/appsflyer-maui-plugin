using System.Text.Json;
using AppsFlyer.Maui.Core;
using AppsFlyer.Maui.Generated;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>Parity checks for <see cref="RpcResolver.ApplyMappings"/> vs js-core applyMappings.</summary>
public sealed class RpcResolverTests
{
    [Fact]
    public void Empty_mappings_pass_params_through_unchanged()
    {
        var src = Json("""{"eventName":"af_purchase"}""");
        var result = RpcResolver.ApplyMappings(src, new Dictionary<string, RpcMap.MappingSpec>());
        Assert.True(JsonElement.DeepEquals(src, result));
    }

    [Fact]
    public void EnableDebug_remaps_enabled_to_isDebug()
    {
        var android = RpcMap.Methods["enableDebug"].Android!;
        var result = RpcResolver.ApplyMappings(Json("""{"enabled":true}"""), android.Mappings);

        Assert.Equal("isDebug", android.WireName);
        Assert.True(result.GetProperty("isDebug").GetBoolean());
        Assert.False(result.TryGetProperty("enabled", out _));
    }

    [Fact]
    public void GenerateInviteLink_android_flattens_parameters_and_renames_referrerCustomerId()
    {
        var mappings = RpcMap.Methods["generateInviteLink"].Android!.Mappings;
        var result = RpcResolver.ApplyMappings(
            Json("""{"awaitResponse":true,"parameters":{"campaign":"c1","referrerCustomerId":"u1","channel":"ch"}}"""),
            mappings);

        Assert.True(result.GetProperty("awaitResponse").GetBoolean());
        Assert.Equal("c1", result.GetProperty("campaign").GetString());
        Assert.Equal("ch", result.GetProperty("channel").GetString());
        Assert.Equal("u1", result.GetProperty("customerId").GetString());
        Assert.False(result.TryGetProperty("parameters", out _));
        Assert.False(result.TryGetProperty("referrerCustomerId", out _));
    }

    [Fact]
    public void SetLogLevel_android_applies_androidLogLevel_transform()
    {
        var mappings = RpcMap.Methods["setLogLevel"].Android!.Mappings;
        var result = RpcResolver.ApplyMappings(Json("""{"logLevel":"verbose"}"""), mappings);
        Assert.Equal("VERBOSE", result.GetProperty("logLevel").GetString());
    }

    [Fact]
    public void LogAdRevenue_android_applies_mediationNetwork_valueMap()
    {
        var mappings = RpcMap.Methods["logAdRevenue"].Android!.Mappings;
        var result = RpcResolver.ApplyMappings(
            Json("""{"monetizationNetwork":"admob","mediationNetwork":"applovinMax","currencyIso4217Code":"USD"}"""),
            mappings);

        Assert.Equal("applovin_max", result.GetProperty("mediationNetwork").GetString());
        Assert.Equal("admob", result.GetProperty("monetizationNetwork").GetString());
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

    private static JsonElement Json(string raw) => JsonDocument.Parse(raw).RootElement.Clone();
}

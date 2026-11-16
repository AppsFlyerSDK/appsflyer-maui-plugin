using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>Exact wire method + params each hand-written facade sends, per schema rpc/mappings.</summary>
[Collection(PlatformOverrideCollection.Name)]
public sealed class FacadePayloadTests : IDisposable
{
    private static readonly Dictionary<string, string> AdditionalParameters = new() { ["currency"] = "USD" };

    public void Dispose() => RpcBridge.PlatformOverride = null;

    [Theory]
    [InlineData("android", "init", """{"devKey":"dev-key"}""")]
    [InlineData("ios", "initialize", """{"devKey":"dev-key","appId":"id123456"}""")]
    public async Task Init_sends_setPluginInfo_then_platform_init(string platform, string initWire, string initParams)
    {
        var requests = await Capture(platform, sdk => sdk.Init("dev-key", "id123456"));

        Assert.Equal(2, requests.Count);
        var version = ExpectedPluginVersion();
        Assert.False(string.IsNullOrEmpty(version));
        Assert.DoesNotContain('+', version);
        AssertRequest(requests[0], "setPluginInfo", new JsonObject { ["plugin"] = "xamarin", ["pluginVersion"] = version });
        AssertRequest(requests[1], initWire, initParams);
    }

    [Theory]
    [InlineData("android", """
        {"channel":"sms","campaign":"spring","referrerName":"Dana","referrerImageUrl":"https://img.example/dana.png",
         "customerId":"cust-42","baseDeepLink":"https://app.example/invite","brandDomain":"go.example",
         "userParams":{"promo":"10off"},"awaitResponse":true}
        """)]
    [InlineData("ios", """
        {"channel":"sms","campaign":"spring","referrerName":"Dana","referrerImageUrl":"https://img.example/dana.png",
         "referrerCustomerId":"cust-42","baseDeepLink":"https://app.example/invite","brandDomain":"go.example",
         "userParams":{"promo":"10off"}}
        """)]
    public async Task GenerateInviteLink_all_fields(string platform, string expectedParams)
    {
        string? link = null;
        var options = new InviteLinkOptions
        {
            Channel = "sms",
            Campaign = "spring",
            ReferrerName = "Dana",
            ReferrerImageUrl = "https://img.example/dana.png",
            CustomerId = "cust-42",
            BaseDeepLink = "https://app.example/invite",
            BrandDomain = "go.example",
            UserParams = new Dictionary<string, string> { ["promo"] = "10off" },
        };

        var requests = await Capture(
            platform,
            async sdk => link = await sdk.GenerateInviteLink(options),
            "\"https://go.example/abc\"");

        AssertRequest(Assert.Single(requests), "generateInviteLink", expectedParams);
        Assert.Equal("https://go.example/abc", link);
    }

    [Theory]
    [InlineData("android", """{"channel":"sms","customerId":"cust-42","awaitResponse":true}""")]
    [InlineData("ios", """{"channel":"sms","referrerCustomerId":"cust-42"}""")]
    public async Task GenerateInviteLink_omits_unset_fields(string platform, string expectedParams)
    {
        var requests = await Capture(
            platform,
            sdk => sdk.GenerateInviteLink(new InviteLinkOptions { Channel = "sms", CustomerId = "cust-42" }));

        AssertRequest(Assert.Single(requests), "generateInviteLink", expectedParams);
    }

    [Theory]
    [InlineData("android")]
    [InlineData("ios")]
    public async Task SetConsentData_all_flags(string platform)
    {
        var requests = await Capture(
            platform,
            sdk => sdk.SetConsentData(new ConsentData(true, true, false, true)));

        AssertRequest(
            Assert.Single(requests),
            "setConsentData",
            """
            {"isUserSubjectToGDPR":true,"hasConsentForDataUsage":true,
             "hasConsentForAdsPersonalization":false,"hasConsentForAdStorage":true}
            """);
    }

    [Theory]
    [InlineData("android")]
    [InlineData("ios")]
    public async Task SetConsentData_omits_unset_flags(string platform)
    {
        var requests = await Capture(platform, sdk => sdk.SetConsentData(new ConsentData(false)));

        AssertRequest(Assert.Single(requests), "setConsentData", """{"isUserSubjectToGDPR":false}""");
    }

    [Theory]
    [InlineData("android", "oneTimePurchase", """
        {"purchaseType":"one_time_purchase","purchaseToken":"gp-token","productId":"coins_100",
         "additionalParameters":{"currency":"USD"}}
        """)]
    [InlineData("android", "subscription", """
        {"purchaseType":"subscription","purchaseToken":"gp-token","productId":"coins_100",
         "additionalParameters":{"currency":"USD"}}
        """)]
    [InlineData("ios", "oneTimePurchase", """
        {"product":{"productId":"coins_100"},"transaction":{"transactionId":"tx-1","purchaseType":"oneTimePurchase"},
         "additionalParameters":{"currency":"USD"}}
        """)]
    [InlineData("ios", "one_time_purchase", """
        {"product":{"productId":"coins_100"},"transaction":{"transactionId":"tx-1","purchaseType":"oneTimePurchase"},
         "additionalParameters":{"currency":"USD"}}
        """)]
    [InlineData("ios", "subscription", """
        {"product":{"productId":"coins_100"},"transaction":{"transactionId":"tx-1","purchaseType":"subscription"},
         "additionalParameters":{"currency":"USD"}}
        """)]
    public async Task ValidateAndLogInAppPurchase_flattens_per_platform(
        string platform,
        string purchaseType,
        string expectedParams)
    {
        JsonElement result = default;
        var requests = await Capture(
            platform,
            async sdk => result = await sdk.ValidateAndLogInAppPurchase(Purchase(purchaseType), AdditionalParameters),
            """{"status":"valid"}""");

        AssertRequest(Assert.Single(requests), "validateAndLogInAppPurchase", expectedParams);
        Assert.True(JsonElement.DeepEquals(JsonElement.Parse("""{"status":"valid"}"""), result), result.ToString());
    }

    [Fact]
    public async Task ValidateAndLogInAppPurchase_returns_default_when_data_absent()
    {
        JsonElement result = default;
        await Capture(
            "android",
            async sdk => result = await sdk.ValidateAndLogInAppPurchase(Purchase("subscription")));

        Assert.Equal(JsonValueKind.Undefined, result.ValueKind);
    }

    [Theory]
    [InlineData("android", "updateServerUninstallToken", """{"token":"0a1b2c3d"}""")]
    [InlineData("ios", "registerUninstall", """{"deviceToken":"0a1b2c3d"}""")]
    public async Task UpdateUninstallToken_uses_platform_wire(string platform, string wire, string expectedParams)
    {
        var requests = await Capture(platform, sdk => sdk.UpdateUninstallToken("0a1b2c3d"));

        AssertRequest(Assert.Single(requests), wire, expectedParams);
    }

    [Theory]
    [InlineData("android")]
    [InlineData("ios")]
    public async Task Start_sends_start(string platform)
    {
        var requests = await Capture(platform, sdk => sdk.Start());

        AssertRequest(Assert.Single(requests), "start", """{"awaitResponse":false}""");
    }

    [Theory]
    [InlineData("android")]
    [InlineData("ios")]
    public async Task LogEvent_sends_logEvent(string platform)
    {
        var requests = await Capture(
            platform,
            sdk => sdk.LogEvent("af_purchase", new Dictionary<string, object?> { ["af_revenue"] = "1" }));

        AssertRequest(
            Assert.Single(requests),
            "logEvent",
            """{"eventName":"af_purchase","eventValues":{"af_revenue":"1"},"awaitResponse":false}""");
    }

    [Theory]
    [InlineData("android")]
    [InlineData("ios")]
    public async Task RegisterConversionListener_sends_registerConversionListener(string platform)
    {
        var requests = await Capture(platform, sdk => sdk.RegisterConversionListener());

        AssertRequest(Assert.Single(requests), "registerConversionListener", "{}");
    }

    [Theory]
    [InlineData("android", "subscribeForDeepLink")]
    [InlineData("ios", "registerDeeplinkListener")]
    public async Task RegisterDeepLinkListener_uses_platform_wire(string platform, string wire)
    {
        var requests = await Capture(platform, sdk => sdk.RegisterDeepLinkListener());

        AssertRequest(Assert.Single(requests), wire, "{}");
    }

    [Theory]
    [InlineData("android", """{"isDisable":true}""")]
    [InlineData("ios", """{"disable":true}""")]
    public async Task SetDisableAdvertisingIdentifiers_maps_flag(string platform, string expectedParams)
    {
        var requests = await Capture(platform, sdk => sdk.SetDisableAdvertisingIdentifiers(true));

        AssertRequest(Assert.Single(requests), "setDisableAdvertisingIdentifiers", expectedParams);
    }

    [Theory]
    [InlineData("android")]
    [InlineData("ios")]
    public async Task Invalid_arguments_throw_and_send_nothing(string platform)
    {
        var requests = await Capture(platform, async sdk =>
        {
            await Assert.ThrowsAsync<ArgumentNullException>(() => sdk.GenerateInviteLink(null!));
            await Assert.ThrowsAsync<ArgumentNullException>(() => sdk.SetConsentData(null!));
            await Assert.ThrowsAsync<ArgumentNullException>(() => sdk.ValidateAndLogInAppPurchase(null!));
            await Assert.ThrowsAsync<ArgumentException>(() => sdk.Init(" "));
        });

        Assert.Empty(requests);
    }

    private static PurchaseDetails Purchase(string purchaseType) => new()
    {
        PurchaseType = purchaseType,
        ProductId = "coins_100",
        PurchaseToken = "gp-token",
        TransactionId = "tx-1",
    };

    private static async Task<List<JsonObject>> Capture(
        string platform,
        Func<AppsFlyerSdk, Task> act,
        string? dataJson = null)
    {
        var transport = new FakeRpcTransport { DefaultHandler = (request, _) => FakeRpcTransport.EchoSuccess(request, dataJson) };
        RpcBridge.PlatformOverride = platform;
        await act(new AppsFlyerSdk(new RpcBridge(transport)));
        return transport.Requests.ConvertAll(r => JsonNode.Parse(r)!.AsObject());
    }

    private static void AssertRequest(JsonObject request, string wire, string expectedParams) =>
        AssertRequest(request, wire, JsonNode.Parse(expectedParams)!);

    private static void AssertRequest(JsonObject request, string wire, JsonNode expectedParams)
    {
        Assert.Equal(wire, request["method"]?.GetValue<string>());
        var actual = request["params"];
        Assert.True(
            JsonNode.DeepEquals(expectedParams, actual),
            $"expected {expectedParams.ToJsonString()} but sent {actual?.ToJsonString() ?? "null"}");
    }

    private static string ExpectedPluginVersion() =>
        typeof(AppsFlyerSdk).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];
}

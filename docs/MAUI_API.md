# API reference

Public surface of the AppsFlyer .NET MAUI plugin (`AppsFlyer.Maui`), built on the AppsFlyerSDK 7 RPC bridge.

Namespace: `AppsFlyer.Maui`. Entry points: `MauiAppBuilder.UseAppsFlyer`, `AppsFlyerSDK.Default`, platform facades `AppsFlyerSDK.Android` / `AppsFlyerSDK.iOS`.

- [API reference](#api-reference)
- [Android and iOS APIs](#android-and-ios-apis)
  - [Initialization flow](#initialization-flow)
  - [UseAppsFlyer](#useappsflyer)
  - [Init](#init)
  - [Start](#start)
  - [SetDebug](#setdebug)
  - [RegisterDeepLinkListener](#registerdeeplinklistener)
  - [RegisterConversionListener](#registerconversionlistener)
  - [RegisterSessionReadyListener](#registersessionreadylistener)
  - [LogEvent](#logevent)
  - [SetCustomerUserId](#setcustomeruserid)
  - [Stop](#stop)
  - [SetAppInviteOneLink](#setappinviteonelink)
  - [SetAdditionalData](#setadditionaldata)
  - [SetResolveDeepLinkURLs](#setresolvedeeplinkurls)
  - [SetOneLinkCustomDomain](#setonelinkcustomdomain)
  - [SetCurrencyCode](#setcurrencycode)
  - [LogLocation](#loglocation)
  - [AnonymizeUser](#anonymizeuser)
  - [GetAppsFlyerUID](#getappsflyeruid)
  - [GetAppsFlyerSDK.ersion](#getAppsFlyerSDK.ersion)
  - [SetHost](#sethost)
  - [GetHostName / GetHostPrefix](#gethostname--gethostprefix)
  - [User PII helpers](#user-pii-helpers)
  - [GenerateInviteLink](#generateinvitelink)
  - [LogInvite](#loginvite)
  - [LogCrossPromoteImpression](#logcrosspromoteimpression)
  - [LogAndOpenStore](#logandopenstore)
  - [SetSharingFilterForPartners](#setsharingfilterforpartners)
  - [SetPartnerData](#setpartnerdata)
  - [ValidateAndLogInAppPurchase](#validateandloginapppurchase)
  - [UpdateUninstallToken](#updateuninstalltoken)
  - [AddPushNotificationDeepLinkPath](#addpushnotificationdeeplinkpath)
  - [AppendParametersToDeepLinkingURL](#appendparameterstodeeplinkingurl)
  - [SetDisableAdvertisingIdentifiers](#setdisableadvertisingidentifiers)
  - [EnableTCFDataCollection](#enabletcfdatacollection)
  - [SetConsentData](#setconsentdata)
  - [LogAdRevenue](#logadrevenue)
  - [SetMinTimeBetweenSessions](#setmintimebetweensessions)
  - [SetInstallId](#setinstallid)
  - [SetDeepLinkTimeout](#setdeeplinktimeout)
  - [EnableFacebookDeferredApplinks](#enablefacebookdeferredapplinks)
  - [PerformDeepLinking](#performdeeplinking)
  - [IsSessionReady / IsStopped](#issessionready--isstopped)
- [Android-only APIs](#android-only-apis)
  - [SetCollectAndroidID](#setcollectandroidid)
  - [SetAndroidIdData / SetImeiData / SetOaidData](#setandroididdata--setimeidata--setoaiddata)
  - [SetDisableNetworkData](#setdisablenetworkdata)
  - [DisableAppSetId](#disableappsetid)
  - [GetOutOfStore / SetOutOfStore](#getoutofstore--setoutofstore)
  - [GetAttributionId](#getattributionid)
  - [IsPreInstalledApp](#ispreinstalledapp)
  - [SetLogLevel](#setloglevel)
  - [SetIsUpdate](#setisupdate)
  - [SetAppId](#setappid)
  - [SetPreinstallAttribution](#setpreinstallattribution)
  - [LogSession](#logsession)
  - [SendPushNotificationData](#sendpushnotificationdata)
  - [CollectDataFromLauncherActivity](#collectdatafromlauncheractivity)
- [iOS-only APIs](#ios-only-apis)
  - [SetDisableCollectASA](#setdisablecollectasa)
  - [SetDisableAppleAdsAttribution](#setdisableappleadsattribution)
  - [SetDisableIDFVCollection](#setdisableidfvcollection)
  - [SetUseReceiptValidationSandbox / SetUseUninstallSandbox](#setusereceiptvalidationsandbox--setuseuninstallsandbox)
  - [SetDisableSKAdNetwork](#setdisableskadnetwork)
  - [SetCurrentDeviceLanguage](#setcurrentdevicelanguage)
  - [SetShouldCollectDeviceName](#setshouldcollectdevicename)
  - [HandlePushNotification](#handlepushnotification)
  - [SetFacebookDeferredAppLink](#setfacebookdeferredapplink)
  - [Lifecycle hooks (internal)](#lifecycle-hooks-internal)
- [Events and deep linking](#events-and-deep-linking)
  - [C# events](#c-events)
  - [DeepLink model](#deeplink-model)
- [Not exposed](#not-exposed)
- [Exceptions](#exceptions)

---

## Android and iOS APIs

### Initialization flow

Recommended call order matches React Native's 7.0 RPC flow. C# events carry payloads; `Register*Listener` only wires the native RPC listeners.

1. `builder.UseAppsFlyer()` in `MauiProgram` (lifecycle + DI only; does not init or start).
2. Resolve or use `AppsFlyerAppsFlyerSDK.Default`.
3. Subscribe to `DeepLinkReceived`, `ConversionDataReceived` / `ConversionDataFailed`, and `SessionReady` **before** starting init. A late first subscriber still gets the last missed payload per event, but only the last one.
4. `await AppsFlyerSDK.RegisterDeepLinkListener()` — call this *before* `Init`, on **both** platforms.
5. `await AppsFlyerSDK.Init(devKey, appId)` — pass Apple app id on iOS; unused on Android but safe to pass always. **Await Init** before conversion/session listeners: iOS native throws if `registerSessionReadyListener` runs before `devKey` / `appleAppID` are set.
6. `await AppsFlyerSDK.SetDebug(true)` — maps to RPC `enableDebug`. Can also run before `Init` if you want earlier logs.
7. `await AppsFlyerSDK.RegisterConversionListener()`.
8. Optional `SetCustomerUserId` / other pre-start config if those values must attach to the install.
9. `await AppsFlyerSDK.RegisterSessionReadyListener()`.
10. Inside the `SessionReady` C# handler: collect consent / ATT if required, then `await AppsFlyerSDK.Start()`.

`RegisterDeepLinkListener` is the one listener that goes *before* `Init`. Conversion and session-ready go *after* `Init` completes (unlike RN's fire-and-forget Promise dispatch, MAUI/iOS must wait for keys).

*Example:*

```csharp
using AppsFlyer.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseAppsFlyer(); // lifecycle + DI; main-thread event dispatch by default
        return builder.Build();
    }
}

// Later (for example in App startup or a page):
var AppsFlyerSDK = AppsFlyerAppsFlyerSDK.Default;

AppsFlyerSDK.DeepLinkReceived += (_, e) =>
{
    var dl = e.DeepLink;
    if (dl.Status == DeepLinkStatus.Found && dl.ClickEvent is not null)
    {
        if (dl.ClickEvent.TryGetValue("deep_link_value", out var value))
            Console.WriteLine(value);
    }
};

AppsFlyerSDK.ConversionDataReceived += (_, e) =>
{
    foreach (var kv in e.Data)
        Console.WriteLine($"{kv.Key}={kv.Value}");
};

AppsFlyerSDK.SessionReady += async (_, _) =>
{
    // await AppsFlyerSDK.SetConsentData(...); // if needed, before start
    await AppsFlyerSDK.Start();
};

await AppsFlyerSDK.RegisterDeepLinkListener();
await AppsFlyerSDK.Init("K2***********99", "id41*****44"); // appId required on iOS
await AppsFlyerSDK.SetDebug(true);
await AppsFlyerSDK.RegisterConversionListener();
// await AppsFlyerSDK.SetCustomerUserId("some_user_id"); // if needed, before start
await AppsFlyerSDK.RegisterSessionReadyListener();
```

**Why the order matters:**

- `RegisterDeepLinkListener` goes *before* `Init` on both platforms so Android does not drop an early deep-link result before a listener exists.
- `RegisterConversionListener` and `RegisterSessionReadyListener` go *after* `await Init`. iOS `AppsFlyerLib` requires `devKey` and `appleAppID` to be set first (uncaught `NSInternalInconsistencyException` otherwise).
- Call `Start` from the `SessionReady` handler, not only chained off `await Init`, if you need consent / ATT first.
- MAUI's `UseAppsFlyer` adds DI + Android `OnCreate` / intent updates and iOS open-URL / continue-user-activity / launch-options; RN has no equivalent host helper.
- Prefer C# events for payloads; call the public `Register*Listener` methods explicitly (they are not invoked by `Init`).

---

### UseAppsFlyer

`MauiAppBuilder.UseAppsFlyer()` registers `AppsFlyerAppsFlyerSDK.Default` in DI, wires the MAUI main-thread event dispatcher by default, configures `Default` early (so lifecycle hooks work before first resolve), and attaches platform lifecycle RPCs. It takes no parameters and does **not** call `Init` or `Start`. To subscribe to events early, use `AppsFlyerAppsFlyerSDK.Default` right after `UseAppsFlyer()`.

*Example:* see [Initialization flow](#initialization-flow).

---

### Init

`Task Init(string devKey, string? appId = null, CancellationToken cancellationToken = default)`

Idempotent. Retries after failure. Sends `setPluginInfo` then native `init`. Does **not** register conversion / deep-link / session-ready listeners — call those explicitly (see [Initialization flow](#initialization-flow)).

| parameter | type | description |
| --------- | ---- | ----------- |
| devKey | string | AppsFlyer dev key. Required. |
| appId | string? | Apple App Store id (for example `id123456789`). Required on iOS; unused on Android. |
| cancellationToken | CancellationToken | optional |

Throws if `devKey` is null/whitespace, or if `appId` is missing when the current platform is iOS.

*Example:*

```csharp
await AppsFlyerSDK.Default.Init("K2***********99", "id41*****44");
```

---

### Start

`Task Start(bool awaitResponse = false, CancellationToken cancellationToken = default)`

Starts the native sdk session. Call from a `SessionReady` handler after `RegisterSessionReadyListener`. Do not treat start as "chained off Init completion" if you still need consent / ATT first; wait for `SessionReady`, apply consent, then start.

| parameter | type | description |
| --------- | ---- | ----------- |
| awaitResponse | bool | When true, wait for the native completion handler instead of resolving when the call is accepted. Default false. |
| cancellationToken | CancellationToken | optional |

*Example:*

```csharp
AppsFlyerSDK.SessionReady += async (_, _) =>
{
    await AppsFlyerSDK.SetConsentData(new ConsentData(isUserSubjectToGdpr: false));
    await AppsFlyerSDK.Start();
};

await AppsFlyerSDK.RegisterDeepLinkListener();
var initTask = AppsFlyerSDK.Init("K2***********99", "id41*****44");
_ = AppsFlyerSDK.RegisterConversionListener();
_ = AppsFlyerSDK.RegisterSessionReadyListener();
await initTask;
```

---

### SetDebug

`Task SetDebug(bool enabled, CancellationToken cancellationToken = default)`

Maps to RPC `enableDebug`. Call as early as possible (before or right after `Init`) for full native debug logs from the start of the session.

| parameter | type | description |
| --------- | ---- | ----------- |
| enabled | bool | true to enable native debug logs |

```csharp
await AppsFlyerSDK.SetDebug(true);
```

---

### RegisterDeepLinkListener

`Task RegisterDeepLinkListener(CancellationToken cancellationToken = default)`

Wires the native deep-link RPC listener. Call **before** `Init` on both platforms. Payloads arrive on `DeepLinkReceived`.

```csharp
AppsFlyerSDK.DeepLinkReceived += (_, e) => { /* ... */ };
await AppsFlyerSDK.RegisterDeepLinkListener();
```

---

### RegisterConversionListener

`Task RegisterConversionListener(CancellationToken cancellationToken = default)`

Wires the native conversion-data RPC listener. Call **synchronously after** starting `Init` (do not wait for `Init` to complete first). Payloads arrive on `ConversionDataReceived` / `ConversionDataFailed`.

```csharp
var initTask = AppsFlyerSDK.Init(devKey, appId);
_ = AppsFlyerSDK.RegisterConversionListener();
await initTask;
```

---

### RegisterSessionReadyListener

`Task RegisterSessionReadyListener(CancellationToken cancellationToken = default)`

Wires the native session-ready RPC listener. Call **synchronously after** starting `Init`, same rule as conversion. When `SessionReady` fires, call `Start` (after consent / ATT if needed).

```csharp
AppsFlyerSDK.SessionReady += async (_, _) => await AppsFlyerSDK.Start();
_ = AppsFlyerSDK.RegisterSessionReadyListener();
```

---

### LogEvent

`Task LogEvent(string eventName, IReadOnlyDictionary<string, object?>? eventValues = null, bool awaitResponse = false, CancellationToken cancellationToken = default)`

Records an in-app event.

| parameter | type | description |
| --------- | ---- | ----------- |
| eventName | string | Event name (AppsFlyer limit: 45 characters) |
| eventValues | dictionary? | optional event values |
| awaitResponse | bool | When true, wait for native completion (server round-trip). Default false (accepted onto AppsFlyerSDK.queue). |

```csharp
await AppsFlyerSDK.LogEvent(
    "af_add_to_cart",
    new Dictionary<string, object?>
    {
        ["af_content_id"] = "id123",
        ["af_currency"] = "USD",
        ["af_revenue"] = "2",
    });
```

There is no `AFInAppEventType` constant bag in this plugin; pass string event names directly.

---

### SetCustomerUserId

`Task SetCustomerUserId(string customerId, CancellationToken cancellationToken = default)`

Sets your custom user id for cross-reference in AppsFlyer reports. Call before `Start` if you need CUID on the install.

| parameter | type | description |
| --------- | ---- | ----------- |
| customerId | string | Your user id |

```csharp
await AppsFlyerSDK.SetCustomerUserId("some_user_id");
```

---

### Stop

`Task Stop(bool shouldStop = true, CancellationToken cancellationToken = default)`

Stops (or resumes) sdk communication for privacy / opt-out scenarios. Default `shouldStop` is **true** (unlike RN's documented default of false).

| parameter | type | description |
| --------- | ---- | ----------- |
| shouldStop | bool | true to stop; false to resume. Default true. |

```csharp
await AppsFlyerSDK.Stop(true);
await AppsFlyerSDK.Stop(false); // resume
```

---

### SetAppInviteOneLink

`Task SetAppInviteOneLink(string oneLinkId, CancellationToken cancellationToken = default)`

Sets the OneLink ID used as the base for user invite links. Call during init, before generating invites.

| parameter | type | description |
| --------- | ---- | ----------- |
| oneLinkId | string | OneLink template id |

```csharp
await AppsFlyerSDK.SetAppInviteOneLink("abcd");
```

---

### SetAdditionalData

`Task SetAdditionalData(IReadOnlyDictionary<string, object?> customData, CancellationToken cancellationToken = default)`

Partner / extra data map. Use only when an integration guide requires it.

| parameter | type | description |
| --------- | ---- | ----------- |
| customData | dictionary | Additional key/value data |

```csharp
await AppsFlyerSDK.SetAdditionalData(new Dictionary<string, object?>
{
    ["val1"] = "data1",
    ["val2"] = false,
    ["val3"] = 23,
});
```

---

### SetResolveDeepLinkURLs

`Task SetResolveDeepLinkURLs(IEnumerable<string> urls, CancellationToken cancellationToken = default)`

ESP domains that wrap your deeplinks and must be resolved. Prefer calling during initialization.

| parameter | type | description |
| --------- | ---- | ----------- |
| urls | IEnumerable&lt;string&gt; | ESP domains |

```csharp
await AppsFlyerSDK.SetResolveDeepLinkURLs(new[] { "click.esp-domain.com" });
```

---

### SetOneLinkCustomDomain

`Task SetOneLinkCustomDomain(IEnumerable<string> domains, CancellationToken cancellationToken = default)`

Branded / custom OneLink domains. Prefer calling during initialization.

| parameter | type | description |
| --------- | ---- | ----------- |
| domains | IEnumerable&lt;string&gt; | Branded domains |

```csharp
await AppsFlyerSDK.SetOneLinkCustomDomain(new[] { "click.mybrand.com" });
```

---

### SetCurrencyCode

`Task SetCurrencyCode(string currencyCode, CancellationToken cancellationToken = default)`

ISO 4217 currency code for in-app purchases (default USD).

| parameter | type | description |
| --------- | ---- | ----------- |
| currencyCode | string | Three-letter code |

```csharp
await AppsFlyerSDK.SetCurrencyCode("GBP");
```

---

### LogLocation

`Task LogLocation(double latitude, double longitude, CancellationToken cancellationToken = default)`

Manually log a location.

| parameter | type | description |
| --------- | ---- | ----------- |
| latitude | double | Latitude |
| longitude | double | Longitude |

```csharp
await AppsFlyerSDK.LogLocation(32.0853, 34.7818);
```

---

### AnonymizeUser

`Task AnonymizeUser(bool shouldAnonymize, CancellationToken cancellationToken = default)`

Anonymize (or restore) user data collection.

| parameter | type | description |
| --------- | ---- | ----------- |
| shouldAnonymize | bool | true to anonymize |

```csharp
await AppsFlyerSDK.AnonymizeUser(true);
```

---

### GetAppsFlyerUID

`Task<string?> GetAppsFlyerUID(CancellationToken cancellationToken = default)`

Returns the AppsFlyer UID.

```csharp
var uid = await AppsFlyerSDK.GetAppsFlyerUID();
```

---

### GetSDKVersion

`Task<string?> GetSDKVersion(CancellationToken cancellationToken = default)`

Returns the native AppsFlyerSDK.version string.

```csharp
var version = await AppsFlyerSDK.GetSDKVersion();
```

---

### SetHost

`Task SetHost(string hostName, string? hostPrefixName = null, CancellationToken cancellationToken = default)`

Overrides the AppsFlyer host / prefix (for example regional endpoints).

| parameter | type | description |
| --------- | ---- | ----------- |
| hostName | string | Host name |
| hostPrefixName | string? | optional prefix |

```csharp
await AppsFlyerSDK.SetHost("appsflyer.com", "myprefix");
```

---

### GetHostName / GetHostPrefix

`Task<string?> GetHostName(...)`  
`Task<string?> GetHostPrefix(...)`

Read back the configured host name / prefix. On this plugin these live on the **shared** `AppsFlyerSDK facade (RN documents them under Android-only).

```csharp
var host = await AppsFlyerSDK.GetHostName();
var prefix = await AppsFlyerSDK.GetHostPrefix();
```

---

### User PII helpers

| method | signature highlight |
| ------ | ------------------- |
| SetUserEmail | `(string email, ...)` |
| SetUserPhone | `(string countryCode, string phoneNumber, ...)` |
| SetUserFirstName | `(string firstName, ...)` |
| SetUserLastName | `(string lastName, ...)` |
| SetUserFbLoginId | `(string fbLoginId, ...)` |
| ClearUserPii | `()` |

```csharp
await AppsFlyerSDK.SetUserEmail("user@example.com");
await AppsFlyerSDK.SetUserPhone("1", "5551234567");
await AppsFlyerSDK.SetUserFirstName("Ada");
await AppsFlyerSDK.SetUserLastName("Lovelace");
await AppsFlyerSDK.SetUserFbLoginId("fb_login_id");
await AppsFlyerSDK.ClearUserPii();
```

---

### GenerateInviteLink

`Task<string?> GenerateInviteLink(InviteLinkOptions options, CancellationToken cancellationToken = default)`

Builds a user-invite OneLink URL. On Android the facade sets `awaitResponse: true` so the link is returned.

| InviteLinkOptions property | type | description |
| -------------------------- | ---- | ----------- |
| Channel | string? | Channel |
| Campaign | string? | Campaign |
| ReferrerName | string? | Referrer display name |
| ReferrerImageUrl | string? | Referrer image URL |
| CustomerId | string? | Mapped to `referrerCustomerId` |
| BaseDeepLink | string? | Base deep link |
| BrandDomain | string? | Brand domain |
| UserParams | IReadOnlyDictionary&lt;string, string&gt;? | Extra params |

```csharp
await AppsFlyerSDK.SetAppInviteOneLink("abcd");
var link = await AppsFlyerSDK.GenerateInviteLink(new InviteLinkOptions
{
    Channel = "email",
    Campaign = "summer",
    CustomerId = "user_42",
    UserParams = new Dictionary<string, string> { ["deep_link_value"] = "promo" },
});
```

---

### LogInvite

`Task LogInvite(string channel, IReadOnlyDictionary<string, string>? eventParameters = null, CancellationToken cancellationToken = default)`

Logs a user-invite event after a successful share.

```csharp
await AppsFlyerSDK.LogInvite("email", new Dictionary<string, string> { ["af_referrer_customer_id"] = "user_42" });
```

---

### LogCrossPromoteImpression

`Task LogCrossPromoteImpression(string appId, string? campaign = null, IReadOnlyDictionary<string, string>? userParams = null, CancellationToken cancellationToken = default)`

Logs a cross-promotion impression.

```csharp
await AppsFlyerSDK.LogCrossPromoteImpression("com.example.other", "xpromo");
```

---

### LogAndOpenStore

`Task LogAndOpenStore(string promotedAppId, string? campaign = null, IReadOnlyDictionary<string, string>? userParams = null, CancellationToken cancellationToken = default)`

Logs cross-promotion click and opens the store.

```csharp
await AppsFlyerSDK.LogAndOpenStore("com.example.other", "xpromo");
```

---

### SetSharingFilterForPartners

`Task SetSharingFilterForPartners(IEnumerable<string> partners, CancellationToken cancellationToken = default)`

Restricts partner sharing. Pass partner identifiers per AppsFlyer docs (for example `"all"`).

```csharp
await AppsFlyerSDK.SetSharingFilterForPartners(new[] { "all" });
```

---

### SetPartnerData

`Task SetPartnerData(string partnerId, IReadOnlyDictionary<string, object?> data, CancellationToken cancellationToken = default)`

Sends partner-specific data.

```csharp
await AppsFlyerSDK.SetPartnerData("partner_id", new Dictionary<string, object?> { ["key"] = "value" });
```

---

### ValidateAndLogInAppPurchase

`Task<JsonElement> ValidateAndLogInAppPurchase(PurchaseDetails purchase, IReadOnlyDictionary<string, string>? additionalParameters = null, CancellationToken cancellationToken = default)`

Validates and logs an in-app purchase. Returns the RPC result `JsonElement` (platform-shaped).

| PurchaseDetails property | type | description |
| ------------------------ | ---- | ----------- |
| ProductId | string | Product id (required) |
| PurchaseType | string | `subscription`, `one_time_purchase`, or `oneTimePurchase` (required) |
| PurchaseToken | string? | Android purchase token |
| TransactionId | string? | iOS StoreKit transaction id |

```csharp
var result = await AppsFlyerSDK.ValidateAndLogInAppPurchase(
    new PurchaseDetails
    {
        ProductId = "sku_premium",
        PurchaseType = "one_time_purchase",
        PurchaseToken = "android_purchase_token", // or TransactionId on iOS
    },
    additionalParameters: new Dictionary<string, string> { ["af_price"] = "9.99" });
```

---

### UpdateUninstallToken

`Task UpdateUninstallToken(string token, CancellationToken cancellationToken = default)`

Maps to RPC `updateServerUninstallToken`. Pass the FCM / APNs token used for uninstall measurement.

```csharp
await AppsFlyerSDK.UpdateUninstallToken("device_push_token");
```

---

### AddPushNotificationDeepLinkPath

`Task AddPushNotificationDeepLinkPath(IEnumerable<string> deepLinkPath, CancellationToken cancellationToken = default)`

JSON path keys used to extract a deep link from push payloads.

```csharp
await AppsFlyerSDK.AddPushNotificationDeepLinkPath(new[] { "af", "deep_link" });
```

---

### AppendParametersToDeepLinkingURL

`Task AppendParametersToDeepLinkingURL(string contains, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)`

When a deep-link URL contains the substring `contains`, appends the given parameters.

```csharp
await AppsFlyerSDK.AppendParametersToDeepLinkingURL(
    "myonelink.com",
    new Dictionary<string, string> { ["is_retargeting"] = "true" });
```

---

### SetDisableAdvertisingIdentifiers

`Task SetDisableAdvertisingIdentifiers(bool disable, CancellationToken cancellationToken = default)`

Disables collection of advertising identifiers when `disable` is true.

```csharp
await AppsFlyerSDK.SetDisableAdvertisingIdentifiers(true);
```

---

### EnableTCFDataCollection

`Task EnableTCFDataCollection(bool shouldCollect, CancellationToken cancellationToken = default)`

Enables TCF (Transparency and Consent Framework) data collection.

```csharp
await AppsFlyerSDK.EnableTCFDataCollection(true);
```

---

### SetConsentData

`Task SetConsentData(ConsentData consent, CancellationToken cancellationToken = default)`

Sends DMA / GDPR-style consent flags. Prefer calling before `Start` when required.

| ConsentData property | type | description |
| -------------------- | ---- | ----------- |
| IsUserSubjectToGdpr | bool | User is subject to GDPR |
| HasConsentForDataUsage | bool? | Consent for data usage |
| HasConsentForAdsPersonalization | bool? | Consent for ads personalization |
| HasConsentForAdStorage | bool? | Consent for ad storage |

```csharp
await AppsFlyerSDK.SetConsentData(new ConsentData(
    isUserSubjectToGdpr: true,
    hasConsentForDataUsage: true,
    hasConsentForAdsPersonalization: false,
    hasConsentForAdStorage: true));
```

---

### LogAdRevenue

`Task LogAdRevenue(string monetizationNetwork, string mediationNetwork, string currencyIso4217Code, double revenue, IReadOnlyDictionary<string, string>? additionalParameters = null, CancellationToken cancellationToken = default)`

Logs ad revenue.

```csharp
await AppsFlyerSDK.LogAdRevenue(
    monetizationNetwork: "admob",
    mediationNetwork: "ironsource",
    currencyIso4217Code: "USD",
    revenue: 0.42,
    additionalParameters: new Dictionary<string, string> { ["ad_unit"] = "banner" });
```

---

### SetMinTimeBetweenSessions

`Task SetMinTimeBetweenSessions(int seconds, CancellationToken cancellationToken = default)`

Minimum seconds between sessions.

```csharp
await AppsFlyerSDK.SetMinTimeBetweenSessions(10);
```

---

### SetInstallId

`Task SetInstallId(string installId, CancellationToken cancellationToken = default)`

Sets a custom install id when your integration requires it.

```csharp
await AppsFlyerSDK.SetInstallId("custom-install-id");
```

---

### SetDeepLinkTimeout

`Task SetDeepLinkTimeout(long timeout, CancellationToken cancellationToken = default)`

Deep-link resolution timeout (native units; typically milliseconds). Call early in init.

```csharp
await AppsFlyerSDK.SetDeepLinkTimeout(3000);
```

---

### EnableFacebookDeferredApplinks

`Task EnableFacebookDeferredApplinks(bool isEnabled, CancellationToken cancellationToken = default)`

Enables Facebook deferred app links handling when integrated.

```csharp
await AppsFlyerSDK.EnableFacebookDeferredApplinks(true);
```

---

### PerformDeepLinking

`Task PerformDeepLinking(string url, bool? shouldTriggerSession = null, CancellationToken cancellationToken = default)`

Resolves / processes a deep-link URL via the AppsFlyerSDK. Shared facade method on MAUI (RN lists this under Android-only).

| parameter | type | description |
| --------- | ---- | ----------- |
| url | string | Deep-link URL |
| shouldTriggerSession | bool? | optional session trigger |

```csharp
await AppsFlyerSDK.PerformDeepLinking("https://click.mybrand.com/abc");
```

---

### IsSessionReady / IsStopped

`Task<bool> IsSessionReady(...)`  
`Task<bool> IsStopped(...)`

Query whether the session-ready signal has been received, or whether the AppsFlyerSDK is currently stopped. `IsStopped` is on the shared facade here (RN documents it under Android-only).

```csharp
if (await AppsFlyerSDK.IsSessionReady())
    await AppsFlyerSDK.Start();

var stopped = await AppsFlyerSDK.IsStopped();
```

---

## Android-only APIs

Access via `AppsFlyerSDK.Default.Android` (or an injected `AppsFlyerSDK`). Throws `PlatformNotSupportedException` off Android.

### SetCollectAndroidID

`Task SetCollectAndroidID(bool isCollect, ...)`

```csharp
await AppsFlyerSDK.Android.SetCollectAndroidID(false);
```

### SetAndroidIdData / SetImeiData / SetOaidData

Manual device identifiers when your privacy / OEM flow requires them.

```csharp
await AppsFlyerSDK.Android.SetAndroidIdData("android_id");
await AppsFlyerSDK.Android.SetImeiData("imei");
await AppsFlyerSDK.Android.SetOaidData("oaid");
```

### SetDisableNetworkData

`Task SetDisableNetworkData(bool isDisable, ...)`

```csharp
await AppsFlyerSDK.Android.SetDisableNetworkData(true);
```

### DisableAppSetId

`Task DisableAppSetId(...)`

```csharp
await AppsFlyerSDK.Android.DisableAppSetId();
```

### GetOutOfStore / SetOutOfStore

```csharp
await AppsFlyerSDK.Android.SetOutOfStore("other");
var source = await AppsFlyerSDK.Android.GetOutOfStore();
```

### GetAttributionId

`Task<string?> GetAttributionId(...)`

Facebook attribution id when available.

```csharp
var attributionId = await AppsFlyerSDK.Android.GetAttributionId();
```

### IsPreInstalledApp

`Task<bool> IsPreInstalledApp(...)`

```csharp
var preinstalled = await AppsFlyerSDK.Android.IsPreInstalledApp();
```

### SetLogLevel

`Task SetLogLevel(string logLevel, ...)`

Native Android log level string (for example `"DEBUG"`). Prefer `SetDebug` for typical apps.

```csharp
await AppsFlyerSDK.Android.SetLogLevel("DEBUG");
```

### SetIsUpdate

`Task SetIsUpdate(bool isUpdate, ...)`

```csharp
await AppsFlyerSDK.Android.SetIsUpdate(true);
```

### SetAppId

`Task SetAppId(string appId, ...)`

Sets the Android application id when you need to override detection.

```csharp
await AppsFlyerSDK.Android.SetAppId("com.example.app");
```

### SetPreinstallAttribution

`Task SetPreinstallAttribution(string mediaSource, string? campaign = null, string? siteId = null, ...)`

```csharp
await AppsFlyerSDK.Android.SetPreinstallAttribution("oem_partner", campaign: "preload", siteId: "site_1");
```

### LogSession

`Task LogSession(...)`

Manually log a session.

```csharp
await AppsFlyerSDK.Android.LogSession();
```

### SendPushNotificationData

`Task SendPushNotificationData(string campaign, string pid, bool? isRetargeting = null, IReadOnlyDictionary<string, string>? additionalParameters = null, ...)`

Android push open attribution. (iOS uses `HandlePushNotification` instead.)

```csharp
await AppsFlyerSDK.Android.SendPushNotificationData(
    campaign: "push_campaign",
    pid: "media_source",
    isRetargeting: true);
```

### CollectDataFromLauncherActivity

**Internal.** Wired by `UseAppsFlyer` on Android `OnCreate` of the launcher activity only, however it was started (launcher icon or deep link). Do not call from app code.

---

## iOS-only APIs

Access via `AppsFlyerAppsFlyerSDK.Default.iOS`. Throws `PlatformNotSupportedException` off iOS.

### SetDisableCollectASA

`Task SetDisableCollectASA(bool disable, ...)`

```csharp
await AppsFlyerSDK.iOS.SetDisableCollectASA(true);
```

### SetDisableAppleAdsAttribution

`Task SetDisableAppleAdsAttribution(bool disable, ...)`

```csharp
await AppsFlyerSDK.iOS.SetDisableAppleAdsAttribution(true);
```

### SetDisableIDFVCollection

`Task SetDisableIDFVCollection(bool disable, ...)`

```csharp
await AppsFlyerSDK.iOS.SetDisableIDFVCollection(true);
```

### SetUseReceiptValidationSandbox / SetUseUninstallSandbox

```csharp
await AppsFlyerSDK.iOS.SetUseReceiptValidationSandbox(true);
await AppsFlyerSDK.iOS.SetUseUninstallSandbox(true);
```

### SetDisableSKAdNetwork

`Task SetDisableSKAdNetwork(bool disable, ...)`

```csharp
await AppsFlyerSDK.iOS.SetDisableSKAdNetwork(true);
```

### SetCurrentDeviceLanguage

`Task SetCurrentDeviceLanguage(string language, ...)`

```csharp
await AppsFlyerSDK.iOS.SetCurrentDeviceLanguage("en-US");
```

### SetShouldCollectDeviceName

`Task SetShouldCollectDeviceName(bool collect, ...)`

```csharp
await AppsFlyerSDK.iOS.SetShouldCollectDeviceName(false);
```

### HandlePushNotification

`Task HandlePushNotification(IReadOnlyDictionary<string, JsonElement> pushPayload, ...)`

iOS push open / deep-link handling from a payload map.

```csharp
await AppsFlyerSDK.iOS.HandlePushNotification(pushPayload);
```

### SetFacebookDeferredAppLink

`Task SetFacebookDeferredAppLink(string? url, ...)`

```csharp
await AppsFlyerSDK.iOS.SetFacebookDeferredAppLink("https://fb.me/...");
```

### Lifecycle hooks (internal)

Wired automatically by `UseAppsFlyer`; do not call from app code:

| method | when |
| ------ | ---- |
| HandleLaunchOptions | `FinishedLaunching` |
| HandleOpenUrl | `OpenUrl` / `SceneOpenUrl` |
| ContinueUserActivity | continue-user-activity (app + scene) |

---

## Events and deep linking

### C# events

Subscribe on `AppsFlyerAppsFlyerSDK. for payloads. Call the public `Register*Listener` methods to wire native RPC listeners ([Initialization flow](#initialization-flow)); unregistration RPCs are [not exposed](#not-exposed). Unsubscribe with `-=` in C# when you no longer need the handler. If an event fires while it has no subscriber, the plugin keeps the last payload and delivers it once to the first handler you add, so a late subscriber still gets the conversion data.

| event | args | description |
| ----- | ---- | ----------- |
| ConversionDataReceived | `ConversionDataEventArgs` | Install / conversion data map (`Data`: `IReadOnlyDictionary<string, JsonElement>`) |
| ConversionDataFailed | `ConversionDataFailedEventArgs` | `Error`, `Message`, `Code` |
| DeepLinkReceived | `DeepLinkEventArgs` | Parsed `DeepLink` |
| SessionReady | `SessionReadyEventArgs` | Native session-ready signal; call `Start` from here |

```csharp
AppsFlyerSDK.ConversionDataReceived += (_, e) =>
{
    if (e.Data.TryGetValue("af_status", out var status))
        Console.WriteLine(status);
};

AppsFlyerSDK.ConversionDataFailed += (_, e) =>
    Console.WriteLine(e.Error ?? e.Message ?? "conversion failed");

AppsFlyerSDK.DeepLinkReceived += (_, e) =>
{
    var dl = e.DeepLink;
    Console.WriteLine($"status={dl.Status} error={dl.Error}");
};

AppsFlyerSDK.SessionReady += async (_, _) => await AppsFlyerSDK.Start();
```

When `UseAppsFlyer` is used, C# event handlers run on the MAUI main thread by default.

### DeepLink model

`DeepLink` exposes:

| member | type | description |
| ------ | ---- | ----------- |
| Status | `DeepLinkStatus` | `Found`, `NotFound`, or `Failure` |
| Error | string? | Error string when present |
| ClickEvent | `IReadOnlyDictionary<string, JsonElement>?` | Nested click / attribution parameters |

Read values from `ClickEvent` by key. Do not rely on convenience getters that may be removed; dictionary access is the stable surface.

Common keys (when present): `deep_link_value`, `deep_link_sub1`…`deep_link_sub10`, `media_source`, `campaign`, `is_deferred`, and other OneLink / attribution fields returned by the native AppsFlyerSDK.

```csharp
AppsFlyerSDK.DeepLinkReceived += (_, e) =>
{
    var dl = e.DeepLink;
    if (dl.Status != DeepLinkStatus.Found || dl.ClickEvent is null)
        return;

    if (dl.ClickEvent.TryGetValue("deep_link_value", out var value))
        Console.WriteLine(value.ToString());

    if (dl.ClickEvent.TryGetValue("is_deferred", out var deferred))
        Console.WriteLine($"deferred={deferred}");
};
```

---

## Not exposed

These schema methods exist in the RPC map but have **no** public or internal facade (`NotExposedRpcMethods`):

| RPC method | notes |
| ---------- | ----- |
| handleOpenURL | Legacy spelling; use lifecycle `HandleOpenUrl` (wired by `UseAppsFlyer`) |
| onPause | Not wrapped |
| unregisterConversionListener | Use C# `-=` on events; native unregister not exposed |
| unregisterDeepLinkListener | Same |
| unregisterSessionReadyListener | Same |

---

## Exceptions

RPC failures surface as `AppsFlyerException` with:

| member | type | description |
| ------ | ---- | ----------- |
| Kind | `AppsFlyerExceptionKind` | `Protocol` or `AppsFlyerSDK. |
| Code | int? | Optional native / protocol code |
| Message | string | Error message |

```csharp
try
{
    await AppsFlyerSDK.Init(devKey, appId);
}
catch (AppsFlyerException ex)
{
    Console.WriteLine($"{ex.Kind} code={ex.Code}: {ex.Message}");
}
```

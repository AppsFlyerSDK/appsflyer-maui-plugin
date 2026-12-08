# API reference

Public surface of the AppsFlyer .NET MAUI plugin (`AppsFlyer.Maui`), built on the AppsFlyerSdk 7 RPC bridge.

Namespace: `AppsFlyer.Maui`. Entry points: `MauiAppBuilder.UseAppsFlyer`, `AppsFlyerSdk.Default`, platform facades `AppsFlyerSdk.Default.Android` / `AppsFlyerSdk.Default.iOS`.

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
  - [GetSdkVersion](#getsdkversion)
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
  - [DisableAutomaticDeferredDeepLink](#disableautomaticdeferreddeeplink)
  - [PerformDeferredDeepLinking](#performdeferreddeeplinking)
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
2. Resolve or use `AppsFlyerSdk.Default`.
3. Subscribe to `DeepLinkReceived`, `ConversionDataReceived` / `ConversionDataFailed`, and `SessionReady` **before** starting init. A late first subscriber still gets the last missed payload per event, but only the last one.
4. `await AppsFlyerSdk.Default.RegisterDeepLinkListener()`: call this *before* `Init`, on **both** platforms.
5. `await AppsFlyerSdk.Default.Init(devKey, appId)`: pass Apple app id on iOS; unused on Android but safe to pass always. **Await Init** before conversion/session listeners: iOS native throws if `registerSessionReadyListener` runs before `devKey` / `appleAppID` are set.
6. `await AppsFlyerSdk.Default.SetDebug(true)`: maps to RPC `enableDebug`. Can also run before `Init` if you want earlier logs.
7. `await AppsFlyerSdk.Default.RegisterConversionListener()`.
8. Optional `SetCustomerUserId` / other pre-start config if those values must attach to the install.
9. `await AppsFlyerSdk.Default.RegisterSessionReadyListener()`.
10. Inside the `SessionReady` C# handler: collect consent / ATT if required, then `await AppsFlyerSdk.Default.Start()`.

To hold the deferred deep link request until consent, call `DisableAutomaticDeferredDeepLink` before step 4 and `PerformDeferredDeepLinking` in step 10, before `Start`. See [PerformDeferredDeepLinking](#performdeferreddeeplinking).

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
            .UseAppsFlyer(); // lifecycle + DI; events stay on native callback thread
        return builder.Build();
    }
}

// Later (for example in App startup or a page):
var sdk = AppsFlyerSdk.Default;

sdk.DeepLinkReceived += (_, e) =>
{
    var dl = e.DeepLink;
    if (dl.Status == DeepLinkStatus.Found && dl.ClickEvent is not null)
    {
        if (dl.ClickEvent.TryGetValue("deep_link_value", out var value))
            Console.WriteLine(value);
    }
};

sdk.ConversionDataReceived += (_, e) =>
{
    foreach (var kv in e.Data)
        Console.WriteLine($"{kv.Key}={kv.Value}");
};

sdk.SessionReady += async (_, _) =>
{
    // await sdk.SetConsentData(...); // if needed, before start
    await sdk.Start();
};

await sdk.RegisterDeepLinkListener();
await sdk.Init("K2***********99", "id41*****44"); // appId required on iOS
await sdk.SetDebug(true);
await sdk.RegisterConversionListener();
// await sdk.SetCustomerUserId("some_user_id"); // if needed, before start
await sdk.RegisterSessionReadyListener();
```

**Why the order matters:**

- `RegisterDeepLinkListener` goes *before* `Init` on both platforms so Android does not drop an early deep-link result before a listener exists.
- `RegisterConversionListener` and `RegisterSessionReadyListener` go *after* `await Init`. iOS `AppsFlyerLib` requires `devKey` and `appleAppID` to be set first (uncaught `NSInternalInconsistencyException` otherwise).
- Call `Start` from the `SessionReady` handler, not only chained off `await Init`, if you need consent / ATT first.
- MAUI's `UseAppsFlyer` adds DI + Android `OnCreate` / intent updates and iOS open-URL / continue-user-activity / launch-options; RN has no equivalent host helper.
- Prefer C# events for payloads; call the public `Register*Listener` methods explicitly (they are not invoked by `Init`).

---

### UseAppsFlyer

`MauiAppBuilder.UseAppsFlyer()` registers `AppsFlyerSdk.Default` in DI and attaches platform lifecycle RPCs. No parameters; does not call `Init` or `Start`. Events fire on the native callback thread — marshal with `MainThread.BeginInvokeOnMainThread` for UI. Subscribe via `AppsFlyerSdk.Default` after `UseAppsFlyer()`.

On Android, `OnCreate` collects only when `savedInstanceState` is null and the activity is the launcher; `OnNewIntent` always calls `CollectDataFromLauncherActivity` after setting the intent.

*Example:* see [Initialization flow](#initialization-flow).

---

### Init

`Task Init(string devKey, string? appId = null, CancellationToken cancellationToken = default)`

Idempotent: first successful or in-flight call wins; same `devKey`/`appId` returns that task; different keys throw `InvalidOperationException`. Retries after failure. Sends `setPluginInfo` then native `init` under one Android RPC gate. Does not register listeners — call those explicitly ([Initialization flow](#initialization-flow)).

| parameter | type | description |
| --------- | ---- | ----------- |
| devKey | string | AppsFlyer dev key. Required. |
| appId | string? | Apple App Store id (for example `id123456789`). Required on iOS; unused on Android. |
| cancellationToken | CancellationToken | optional |

Throws if `devKey` is null/whitespace, or if `appId` is missing when the current platform is iOS.

*Example:*

```csharp
await AppsFlyerSdk.Default.Init("K2***********99", "id41*****44");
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
AppsFlyerSdk.Default.SessionReady += async (_, _) =>
{
    await AppsFlyerSdk.Default.SetConsentData(new ConsentData(isUserSubjectToGdpr: false));
    await AppsFlyerSdk.Default.Start();
};

await AppsFlyerSdk.Default.RegisterDeepLinkListener();
await AppsFlyerSdk.Default.Init("K2***********99", "id41*****44");
await AppsFlyerSdk.Default.RegisterConversionListener();
await AppsFlyerSdk.Default.RegisterSessionReadyListener();
```

---

### SetDebug

`Task SetDebug(bool enabled, CancellationToken cancellationToken = default)`

Maps to RPC `enableDebug`. Call as early as possible (before or right after `Init`) for full native debug logs from the start of the session.

| parameter | type | description |
| --------- | ---- | ----------- |
| enabled | bool | true to enable native debug logs |

```csharp
await AppsFlyerSdk.Default.SetDebug(true);
```

---

### RegisterDeepLinkListener

`Task RegisterDeepLinkListener(CancellationToken cancellationToken = default)`

Wires the native deep-link RPC listener. Call **before** `Init` on both platforms. Payloads arrive on `DeepLinkReceived`.

```csharp
AppsFlyerSdk.Default.DeepLinkReceived += (_, e) => { /* ... */ };
await AppsFlyerSdk.Default.RegisterDeepLinkListener();
```

---

### RegisterConversionListener

`Task RegisterConversionListener(CancellationToken cancellationToken = default)`

Wires the native conversion-data RPC listener. Call **after** `await Init` completes (iOS requires `devKey` / `appleAppID` first). Payloads arrive on `ConversionDataReceived` / `ConversionDataFailed`.

```csharp
await AppsFlyerSdk.Default.Init(devKey, appId);
await AppsFlyerSdk.Default.RegisterConversionListener();
```

---

### RegisterSessionReadyListener

`Task RegisterSessionReadyListener(CancellationToken cancellationToken = default)`

Wires the native session-ready RPC listener. Call **after** `await Init`, same rule as conversion. When `SessionReady` fires, call `Start` (after consent / ATT if needed).

```csharp
AppsFlyerSdk.Default.SessionReady += async (_, _) => await AppsFlyerSdk.Default.Start();
await AppsFlyerSdk.Default.Init(devKey, appId);
await AppsFlyerSdk.Default.RegisterSessionReadyListener();
```

---

### LogEvent

`Task LogEvent(string eventName, IReadOnlyDictionary<string, object?>? eventValues = null, bool awaitResponse = false, CancellationToken cancellationToken = default)`

Records an in-app event.

| parameter | type | description |
| --------- | ---- | ----------- |
| eventName | string | Event name (AppsFlyer limit: 45 characters) |
| eventValues | dictionary? | optional event values |
| awaitResponse | bool | When true, wait for native completion (server round-trip). Default false (accepted onto the SDK queue). |

```csharp
await AppsFlyerSdk.Default.LogEvent(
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
await AppsFlyerSdk.Default.SetCustomerUserId("some_user_id");
```

---

### Stop

`Task Stop(bool shouldStop = true, CancellationToken cancellationToken = default)`

Stops (or resumes) sdk communication for privacy / opt-out scenarios. Default `shouldStop` is **true** (unlike RN's documented default of false).

| parameter | type | description |
| --------- | ---- | ----------- |
| shouldStop | bool | true to stop; false to resume. Default true. |

```csharp
await AppsFlyerSdk.Default.Stop(true);
await AppsFlyerSdk.Default.Stop(false); // resume
```

---

### SetAppInviteOneLink

`Task SetAppInviteOneLink(string oneLinkId, CancellationToken cancellationToken = default)`

Sets the OneLink ID used as the base for user invite links. Call during init, before generating invites.

| parameter | type | description |
| --------- | ---- | ----------- |
| oneLinkId | string | OneLink template id |

```csharp
await AppsFlyerSdk.Default.SetAppInviteOneLink("abcd");
```

---

### SetAdditionalData

`Task SetAdditionalData(IReadOnlyDictionary<string, object?> customData, CancellationToken cancellationToken = default)`

Partner / extra data map. Use only when an integration guide requires it.

| parameter | type | description |
| --------- | ---- | ----------- |
| customData | dictionary | Additional key/value data |

```csharp
await AppsFlyerSdk.Default.SetAdditionalData(new Dictionary<string, object?>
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
await AppsFlyerSdk.Default.SetResolveDeepLinkURLs(new[] { "click.esp-domain.com" });
```

---

### SetOneLinkCustomDomain

`Task SetOneLinkCustomDomain(IEnumerable<string> domains, CancellationToken cancellationToken = default)`

Branded / custom OneLink domains. Prefer calling during initialization.

| parameter | type | description |
| --------- | ---- | ----------- |
| domains | IEnumerable&lt;string&gt; | Branded domains |

```csharp
await AppsFlyerSdk.Default.SetOneLinkCustomDomain(new[] { "click.mybrand.com" });
```

---

### SetCurrencyCode

`Task SetCurrencyCode(string currencyCode, CancellationToken cancellationToken = default)`

ISO 4217 currency code for in-app purchases (default USD).

| parameter | type | description |
| --------- | ---- | ----------- |
| currencyCode | string | Three-letter code |

```csharp
await AppsFlyerSdk.Default.SetCurrencyCode("GBP");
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
await AppsFlyerSdk.Default.LogLocation(32.0853, 34.7818);
```

---

### AnonymizeUser

`Task AnonymizeUser(bool shouldAnonymize, CancellationToken cancellationToken = default)`

Anonymize (or restore) user data collection.

| parameter | type | description |
| --------- | ---- | ----------- |
| shouldAnonymize | bool | true to anonymize |

```csharp
await AppsFlyerSdk.Default.AnonymizeUser(true);
```

---

### GetAppsFlyerUID

`Task<string?> GetAppsFlyerUID(CancellationToken cancellationToken = default)`

Returns the AppsFlyer UID.

```csharp
var uid = await AppsFlyerSdk.Default.GetAppsFlyerUID();
```

---

### GetSdkVersion

`Task<string?> GetSdkVersion(CancellationToken cancellationToken = default)`

Returns the native AppsFlyer SDK version string.

```csharp
var version = await AppsFlyerSdk.Default.GetSdkVersion();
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
await AppsFlyerSdk.Default.SetHost("appsflyer.com", "myprefix");
```

---

### GetHostName / GetHostPrefix

`Task<string?> GetHostName(...)`  
`Task<string?> GetHostPrefix(...)`

Read back the configured host name / prefix. On this plugin these live on the **shared** `AppsFlyerSdk` facade (RN documents them under Android-only).

```csharp
var host = await AppsFlyerSdk.Default.GetHostName();
var prefix = await AppsFlyerSdk.Default.GetHostPrefix();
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
await AppsFlyerSdk.Default.SetUserEmail("user@example.com");
await AppsFlyerSdk.Default.SetUserPhone("1", "5551234567");
await AppsFlyerSdk.Default.SetUserFirstName("Ada");
await AppsFlyerSdk.Default.SetUserLastName("Lovelace");
await AppsFlyerSdk.Default.SetUserFbLoginId("fb_login_id");
await AppsFlyerSdk.Default.ClearUserPii();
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
await AppsFlyerSdk.Default.SetAppInviteOneLink("abcd");
var link = await AppsFlyerSdk.Default.GenerateInviteLink(new InviteLinkOptions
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
await AppsFlyerSdk.Default.LogInvite("email", new Dictionary<string, string> { ["af_referrer_customer_id"] = "user_42" });
```

---

### LogCrossPromoteImpression

`Task LogCrossPromoteImpression(string appId, string? campaign = null, IReadOnlyDictionary<string, string>? userParams = null, CancellationToken cancellationToken = default)`

Logs a cross-promotion impression.

```csharp
await AppsFlyerSdk.Default.LogCrossPromoteImpression("com.example.other", "xpromo");
```

---

### LogAndOpenStore

`Task LogAndOpenStore(string promotedAppId, string? campaign = null, IReadOnlyDictionary<string, string>? userParams = null, CancellationToken cancellationToken = default)`

Logs cross-promotion click and opens the store.

```csharp
await AppsFlyerSdk.Default.LogAndOpenStore("com.example.other", "xpromo");
```

---

### SetSharingFilterForPartners

`Task SetSharingFilterForPartners(IEnumerable<string> partners, CancellationToken cancellationToken = default)`

Restricts partner sharing. Pass partner identifiers per AppsFlyer docs (for example `"all"`).

```csharp
await AppsFlyerSdk.Default.SetSharingFilterForPartners(new[] { "all" });
```

---

### SetPartnerData

`Task SetPartnerData(string partnerId, IReadOnlyDictionary<string, object?> data, CancellationToken cancellationToken = default)`

Sends partner-specific data.

```csharp
await AppsFlyerSdk.Default.SetPartnerData("partner_id", new Dictionary<string, object?> { ["key"] = "value" });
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
var result = await AppsFlyerSdk.Default.ValidateAndLogInAppPurchase(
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
await AppsFlyerSdk.Default.UpdateUninstallToken("device_push_token");
```

---

### AddPushNotificationDeepLinkPath

`Task AddPushNotificationDeepLinkPath(IEnumerable<string> deepLinkPath, CancellationToken cancellationToken = default)`

JSON path keys used to extract a deep link from push payloads.

```csharp
await AppsFlyerSdk.Default.AddPushNotificationDeepLinkPath(new[] { "af", "deep_link" });
```

---

### AppendParametersToDeepLinkingURL

`Task AppendParametersToDeepLinkingURL(string contains, IReadOnlyDictionary<string, string> parameters, CancellationToken cancellationToken = default)`

When a deep-link URL contains the substring `contains`, appends the given parameters.

```csharp
await AppsFlyerSdk.Default.AppendParametersToDeepLinkingURL(
    "myonelink.com",
    new Dictionary<string, string> { ["is_retargeting"] = "true" });
```

---

### SetDisableAdvertisingIdentifiers

`Task SetDisableAdvertisingIdentifiers(bool disable, CancellationToken cancellationToken = default)`

Disables collection of advertising identifiers when `disable` is true.

```csharp
await AppsFlyerSdk.Default.SetDisableAdvertisingIdentifiers(true);
```

---

### EnableTCFDataCollection

`Task EnableTCFDataCollection(bool shouldCollect, CancellationToken cancellationToken = default)`

Enables TCF (Transparency and Consent Framework) data collection.

```csharp
await AppsFlyerSdk.Default.EnableTCFDataCollection(true);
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
await AppsFlyerSdk.Default.SetConsentData(new ConsentData(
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
await AppsFlyerSdk.Default.LogAdRevenue(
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
await AppsFlyerSdk.Default.SetMinTimeBetweenSessions(10);
```

---

### SetInstallId

`Task SetInstallId(string installId, CancellationToken cancellationToken = default)`

Sets a custom install id when your integration requires it.

```csharp
await AppsFlyerSdk.Default.SetInstallId("custom-install-id");
```

---

### SetDeepLinkTimeout

`Task SetDeepLinkTimeout(long timeout, CancellationToken cancellationToken = default)`

Deep-link resolution timeout (native units; typically milliseconds). Call early in init.

```csharp
await AppsFlyerSdk.Default.SetDeepLinkTimeout(3000);
```

---

### EnableFacebookDeferredApplinks

`Task EnableFacebookDeferredApplinks(bool isEnabled, CancellationToken cancellationToken = default)`

Enables Facebook deferred app links handling when integrated.

```csharp
await AppsFlyerSdk.Default.EnableFacebookDeferredApplinks(true);
```

---

### PerformDeepLinking

`Task PerformDeepLinking(string url, bool? shouldTriggerSession = null, CancellationToken cancellationToken = default)`

Resolves / processes a deep-link URL via the AppsFlyerSdk. Shared facade method on MAUI (RN lists this under Android-only).

| parameter | type | description |
| --------- | ---- | ----------- |
| url | string | Deep-link URL |
| shouldTriggerSession | bool? | optional session trigger |

```csharp
await AppsFlyerSdk.Default.PerformDeepLinking("https://click.mybrand.com/abc");
```

---

### DisableAutomaticDeferredDeepLink

`Task DisableAutomaticDeferredDeepLink(CancellationToken cancellationToken = default)`

Turns on manual mode for the deferred deep link (DDL) request. Native SDK 7.1.0 or later. The SDK no longer sends the DDL request on its own; you send it later with [PerformDeferredDeepLinking](#performdeferreddeeplinking), for example after your consent screen. Direct deep links still arrive on `DeepLinkReceived` as before.

- Call it before `Init`, on every launch. The setting lives in memory only.
- A call after `Init` logs a native warning and still sets the flag, but the automatic request may already be gone.
- If you never call `PerformDeferredDeepLinking`, there's no DDL request and no deferred `DeepLinkReceived` payload.

```csharp
await sdk.DisableAutomaticDeferredDeepLink();
await sdk.RegisterDeepLinkListener();
await sdk.Init("K2***********99", "id41*****44");
```

---

### PerformDeferredDeepLinking

`Task PerformDeferredDeepLinking(CancellationToken cancellationToken = default)`

Sends the deferred deep link request in manual mode. The result arrives on `DeepLinkReceived`. Call it after `await Init`, when your app is ready, usually in the `SessionReady` handler before `Start`. A call after `Start` in the same first-launch process also works; the DDL request then goes after the launch request.

The SDK sends the request only if all of these hold. Otherwise nothing is sent and native logs `performDeferredDeepLinking() ignored: <reason>`. The task completes either way, so don't use it to tell whether a request went out.

- `DisableAutomaticDeferredDeepLink` was called before `Init`.
- `RegisterDeepLinkListener` was called.
- This is the first launch of the install.
- No direct deep link (app link, universal link, URL scheme) arrived first. `PerformDeepLinking(url)` and iOS `HandlePushNotification` don't count.
- The request wasn't sent yet. A second call does nothing.

```csharp
sdk.SessionReady += async (_, _) =>
{
    if (await ShowConsentScreen())
        await sdk.PerformDeferredDeepLinking();
    await sdk.Start();
};
```

---

### IsSessionReady / IsStopped

`Task<bool> IsSessionReady(...)`  
`Task<bool> IsStopped(...)`

Query whether the session-ready signal has been received, or whether the AppsFlyerSdk is currently stopped. `IsStopped` is on the shared facade here (RN documents it under Android-only).

```csharp
if (await AppsFlyerSdk.Default.IsSessionReady())
    await AppsFlyerSdk.Default.Start();

var stopped = await AppsFlyerSdk.Default.IsStopped();
```

---

## Android-only APIs

Access via `AppsFlyerSdk.Default.Android` (or an injected `AppsFlyerSdk`). Throws `PlatformNotSupportedException` off Android.

### SetCollectAndroidID

`Task SetCollectAndroidID(bool isCollect, ...)`

```csharp
await AppsFlyerSdk.Default.Android.SetCollectAndroidID(false);
```

### SetAndroidIdData / SetImeiData / SetOaidData

Manual device identifiers when your privacy / OEM flow requires them.

```csharp
await AppsFlyerSdk.Default.Android.SetAndroidIdData("android_id");
await AppsFlyerSdk.Default.Android.SetImeiData("imei");
await AppsFlyerSdk.Default.Android.SetOaidData("oaid");
```

### SetDisableNetworkData

`Task SetDisableNetworkData(bool isDisable, ...)`

```csharp
await AppsFlyerSdk.Default.Android.SetDisableNetworkData(true);
```

### DisableAppSetId

`Task DisableAppSetId(...)`

```csharp
await AppsFlyerSdk.Default.Android.DisableAppSetId();
```

### GetOutOfStore / SetOutOfStore

```csharp
await AppsFlyerSdk.Default.Android.SetOutOfStore("other");
var source = await AppsFlyerSdk.Default.Android.GetOutOfStore();
```

### GetAttributionId

`Task<string?> GetAttributionId(...)`

Facebook attribution id when available.

```csharp
var attributionId = await AppsFlyerSdk.Default.Android.GetAttributionId();
```

### IsPreInstalledApp

`Task<bool> IsPreInstalledApp(...)`

```csharp
var preinstalled = await AppsFlyerSdk.Default.Android.IsPreInstalledApp();
```

### SetLogLevel

`Task SetLogLevel(string logLevel, ...)`

Native Android log level string (for example `"DEBUG"`). Prefer `SetDebug` for typical apps.

```csharp
await AppsFlyerSdk.Default.Android.SetLogLevel("DEBUG");
```

### SetIsUpdate

`Task SetIsUpdate(bool isUpdate, ...)`

```csharp
await AppsFlyerSdk.Default.Android.SetIsUpdate(true);
```

### SetAppId

`Task SetAppId(string appId, ...)`

Sets the Android application id when you need to override detection.

```csharp
await AppsFlyerSdk.Default.Android.SetAppId("com.example.app");
```

### SetPreinstallAttribution

`Task SetPreinstallAttribution(string mediaSource, string? campaign = null, string? siteId = null, ...)`

```csharp
await AppsFlyerSdk.Default.Android.SetPreinstallAttribution("oem_partner", campaign: "preload", siteId: "site_1");
```

### LogSession

`Task LogSession(...)`

Manually log a session.

```csharp
await AppsFlyerSdk.Default.Android.LogSession();
```

### SendPushNotificationData

`Task SendPushNotificationData(string campaign, string pid, bool? isRetargeting = null, IReadOnlyDictionary<string, string>? additionalParameters = null, ...)`

Android push open attribution. (iOS uses `HandlePushNotification` instead.)

```csharp
await AppsFlyerSdk.Default.Android.SendPushNotificationData(
    campaign: "push_campaign",
    pid: "media_source",
    isRetargeting: true);
```

### CollectDataFromLauncherActivity

**Internal.** `UseAppsFlyer` wires this on Android for launcher cold-start `OnCreate` when `savedInstanceState is null` (whether started from the launcher icon or a deep link) and for `OnNewIntent`. Process restore (`savedInstanceState != null`) skips the `OnCreate` call. Do not call from app code.

---

## iOS-only APIs

Access via `AppsFlyerSdk.Default.iOS`. Throws `PlatformNotSupportedException` off iOS.

### SetDisableCollectASA

`Task SetDisableCollectASA(bool disable, ...)`

```csharp
await AppsFlyerSdk.Default.iOS.SetDisableCollectASA(true);
```

### SetDisableAppleAdsAttribution

`Task SetDisableAppleAdsAttribution(bool disable, ...)`

```csharp
await AppsFlyerSdk.Default.iOS.SetDisableAppleAdsAttribution(true);
```

### SetDisableIDFVCollection

`Task SetDisableIDFVCollection(bool disable, ...)`

```csharp
await AppsFlyerSdk.Default.iOS.SetDisableIDFVCollection(true);
```

### SetUseReceiptValidationSandbox / SetUseUninstallSandbox

```csharp
await AppsFlyerSdk.Default.iOS.SetUseReceiptValidationSandbox(true);
await AppsFlyerSdk.Default.iOS.SetUseUninstallSandbox(true);
```

### SetDisableSKAdNetwork

`Task SetDisableSKAdNetwork(bool disable, ...)`

```csharp
await AppsFlyerSdk.Default.iOS.SetDisableSKAdNetwork(true);
```

### SetCurrentDeviceLanguage

`Task SetCurrentDeviceLanguage(string language, ...)`

```csharp
await AppsFlyerSdk.Default.iOS.SetCurrentDeviceLanguage("en-US");
```

### SetShouldCollectDeviceName

`Task SetShouldCollectDeviceName(bool collect, ...)`

```csharp
await AppsFlyerSdk.Default.iOS.SetShouldCollectDeviceName(false);
```

### HandlePushNotification

`Task HandlePushNotification(IReadOnlyDictionary<string, JsonElement> pushPayload, ...)`

iOS push open / deep-link handling from a payload map.

```csharp
await AppsFlyerSdk.Default.iOS.HandlePushNotification(pushPayload);
```

### SetFacebookDeferredAppLink

`Task SetFacebookDeferredAppLink(string? url, ...)`

```csharp
await AppsFlyerSdk.Default.iOS.SetFacebookDeferredAppLink("https://fb.me/...");
```

### Lifecycle hooks (internal)

Wired automatically by `UseAppsFlyer`; do not call from app code:

| method | when |
| ------ | ---- |
| HandleLaunchOptions | `FinishedLaunching` |
| HandleOpenUrl | `OpenUrl` / `SceneWillConnect` / `SceneOpenUrl` |
| ContinueUserActivity | `ContinueUserActivity` / `SceneWillConnect` / `SceneContinueUserActivity` |

---

## Events and deep linking

### C# events

Subscribe on `AppsFlyerSdk` for payloads. Wire native listeners with `Register*Listener` ([Initialization flow](#initialization-flow)); unregister RPCs are [not exposed](#not-exposed). Use `-=` to unsubscribe. If an event fires with no handlers, only the last missed payload is replayed to the first `+=`; earlier ones are dropped.

| event | args | description |
| ----- | ---- | ----------- |
| ConversionDataReceived | `ConversionDataEventArgs` | Install / conversion data map (`Data`: `IReadOnlyDictionary<string, JsonElement>`) |
| ConversionDataFailed | `ConversionDataFailedEventArgs` | `Error`, `Message`, `Code` |
| DeepLinkReceived | `DeepLinkEventArgs` | Parsed `DeepLink` |
| SessionReady | `SessionReadyEventArgs` | Native session-ready signal; call `Start` from here |

```csharp
AppsFlyerSdk.Default.ConversionDataReceived += (_, e) =>
{
    if (e.Data.TryGetValue("af_status", out var status))
        Console.WriteLine(status);
};

AppsFlyerSdk.Default.ConversionDataFailed += (_, e) =>
    Console.WriteLine(e.Error ?? e.Message ?? "conversion failed");

AppsFlyerSdk.Default.DeepLinkReceived += (_, e) =>
{
    var dl = e.DeepLink;
    Console.WriteLine($"status={dl.Status} error={dl.Error}");
};

AppsFlyerSdk.Default.SessionReady += async (_, _) => await AppsFlyerSdk.Default.Start();
```

Handlers run on the native callback thread. Marshal to the main thread for UI updates.

### DeepLink model

`DeepLink` exposes:

| member | type | description |
| ------ | ---- | ----------- |
| Status | `DeepLinkStatus` | `Found`, `NotFound`, or `Failure` |
| Error | string? | Error string when present |
| ClickEvent | `IReadOnlyDictionary<string, JsonElement>?` | Nested click / attribution parameters |

Read values from `ClickEvent` by key. Do not rely on convenience getters that may be removed; dictionary access is the stable surface.

Common keys (when present): `deep_link_value`, `deep_link_sub1`…`deep_link_sub10`, `media_source`, `campaign`, `is_deferred`, and other OneLink / attribution fields returned by the native AppsFlyerSdk.

```csharp
AppsFlyerSdk.Default.DeepLinkReceived += (_, e) =>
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
| Kind | `AppsFlyerExceptionKind` | `Protocol` or `Sdk` |
| Code | int? | Optional native / protocol code |
| Message | string | Error message |

```csharp
try
{
    await AppsFlyerSdk.Default.Init(devKey, appId);
}
catch (AppsFlyerException ex)
{
    Console.WriteLine($"{ex.Kind} code={ex.Code}: {ex.Message}");
}
```

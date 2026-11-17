# Migrate from the 6.x Xamarin bindings to AppsFlyer.Maui

This guide moves an app from the 6.x Xamarin-era bindings to the MAUI plugin on SDK 7.

| | 6.x | 7.x (this repo) |
| --- | --- | --- |
| Android package | `AppsFlyerXamarinBindingAndroid` | `AppsFlyer.Maui` |
| iOS package | `AppsFlyerXamarinBinding` | `AppsFlyer.Maui` |
| API style | Native SDK classes (`AppsFlyerLib.Instance`, `AppsFlyerLib.Shared`) bound 1:1 | One C# facade, `AppsFlyerSdk.Default`, over the SDK 7 RPC bridge |
| Init location | `MainActivity.OnCreate` / `AppDelegate.FinishedLaunching` | Shared code, after `UseAppsFlyer()` in `MauiProgram` |
| Callbacks | Delegate and listener classes | C# events |
| Calls | Synchronous | `Task`-returning (`await`) |
| Runtime | .NET 8 to 10 | .NET 10, Android API 23+, iOS 15.0+ |

The two old packages collapse into one. You write init, events, and deep-link handling once for both platforms instead of once per platform project.

## Before you start

- Install the .NET 10 SDK and the MAUI workload. See [Requirements](../README.md#requirements).
- Get your dev key and, for iOS, your Apple app id (for example `id1234567890`).
- Plan to test on a device or simulator. The call order changed (see [Call order](#call-order)), and a wrong order fails at runtime.

## Step 1: swap the packages

Remove both old packages and add the new one.

```bash
dotnet remove package AppsFlyerXamarinBindingAndroid
dotnet remove package AppsFlyerXamarinBinding
dotnet add package AppsFlyer.Maui --version 7.0.4-preview
```

If you used to reference the old packages from separate Android and iOS projects, reference `AppsFlyer.Maui` from your single MAUI app project. NuGet pulls the platform bindings for you.

Delete these when you remove the old packages:

- `using Com.Appsflyer;` and `using AppsFlyerXamarinBinding;` directives.
- `AppsFlyerConversionDelegate`, `DeepLinkListener`, `AppsFlyerLibDelegate`, and `AppsFlyerDeepLinkDelegate` subclasses.
- Manual `GooglePlayServicesLib` or `.dll` references from the manual-install steps in the old READMEs.
- `INSTALL_REFERRER` broadcast receiver entries from `AndroidManifest.xml`, unless another SDK in your app needs them.

## Step 2: register the plugin

Both platforms. Add `UseAppsFlyer()` to `MauiProgram`. It registers `AppsFlyerSdk.Default` in DI and forwards Android and iOS lifecycle calls. It doesn't init or start the SDK.

```csharp
using AppsFlyer.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseAppsFlyer();
        return builder.Build();
    }
}
```

With this in place, remove any `AppsFlyerLib.Shared.HandleOpenUrl`, `ContinueUserActivity`, and Android `OnNewIntent` forwarding you added by hand. See [`UseAppsFlyer`](MAUI_API.md#useappsflyer).

## Call order

6.x started the SDK in one place (`Init` then `Start`, or property sets then `Start`). In 7.x, `Start` waits for the `SessionReady` event so you can collect consent first. Use this order on both platforms:

- Subscribe to `DeepLinkReceived`, `ConversionDataReceived`, `ConversionDataFailed`, and `SessionReady`.
- `await RegisterDeepLinkListener()` before `Init`.
- `await Init(devKey, appId)`.
- `await RegisterConversionListener()` and `await RegisterSessionReadyListener()` after `Init` completes. iOS throws if you register them before the dev key and app id are set.
- Call `Start()` inside the `SessionReady` handler.

The full rationale is in [Initialization flow](MAUI_API.md#initialization-flow).

## Init and start

### Android

6.x (`MainActivity.OnCreate`):

```csharp
using Com.Appsflyer;

AppsFlyerLib appsFlyerLib = AppsFlyerLib.Instance;
appsFlyerLib.SetDebugLog(true);
appsFlyerLib.Init("YOUR_DEV_KEY", new AppsFlyerConversionDelegate(this), this.ApplicationContext);
appsFlyerLib.SubscribeForDeepLink(new DeepLinkListener(this));
appsFlyerLib.Start(this);
```

7.x (shared code, for example `App` startup):

```csharp
using AppsFlyer.Maui;

var sdk = AppsFlyerSdk.Default;

sdk.SessionReady += async (_, _) => await sdk.Start();

await sdk.RegisterDeepLinkListener();
await sdk.Init("YOUR_DEV_KEY");
await sdk.SetDebug(true);
await sdk.RegisterConversionListener();
await sdk.RegisterSessionReadyListener();
```

### iOS

6.x (`AppDelegate`):

```csharp
using AppsFlyerXamarinBinding;

public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
{
    AppsFlyerLib.Shared.AppleAppID = "id1234567890";
    AppsFlyerLib.Shared.AppsFlyerDevKey = "YOUR_DEV_KEY";
    AppsFlyerLib.Shared.Delegate = afDelegate;                // AppsFlyerLibDelegate
    AppsFlyerLib.Shared.DeepLinkDelegate = deepLinkDelegate;  // AppsFlyerDeepLinkDelegate
    AppsFlyerLib.Shared.IsDebug = true;
    return true;
}

public override void OnActivated(UIApplication application)
{
    AppsFlyerLib.Shared.Start();
}
```

7.x (the same shared code as Android; pass the Apple app id):

```csharp
using AppsFlyer.Maui;

var sdk = AppsFlyerSdk.Default;

sdk.SessionReady += async (_, _) => await sdk.Start();

await sdk.RegisterDeepLinkListener();
await sdk.Init("YOUR_DEV_KEY", "id1234567890"); // appId is required on iOS, ignored on Android
await sdk.SetDebug(true);
await sdk.RegisterConversionListener();
await sdk.RegisterSessionReadyListener();
```

Passing the Apple app id on Android is safe, so one `Init` call serves both platforms. `Init` throws if the dev key is empty or if the app id is missing on iOS. See [`Init`](MAUI_API.md#init).

## Events

Pass the event name as a string. The plugin has no `AFInAppEventType` or `AFEventName` constants. Use the raw value, such as `af_add_to_cart`.

### Android

6.x:

```csharp
var eventValues = new Dictionary<string, Java.Lang.Object>
{
    { AFInAppEventParameterName.Price, 2 },
    { AFInAppEventParameterName.Currency, "USD" },
    { AFInAppEventParameterName.Quantity, "1" },
};
AppsFlyerLib.Instance.LogEvent(this.BaseContext, AFInAppEventType.Purchase, eventValues);
```

7.x:

```csharp
await AppsFlyerSdk.Default.LogEvent(
    "af_purchase",
    new Dictionary<string, object?>
    {
        ["af_price"] = 2,
        ["af_currency"] = "USD",
        ["af_quantity"] = "1",
    });
```

### iOS

6.x:

```csharp
var addToCartEvent = new NSDictionary(
    AFEventParameter.AFEventParamContentId, "id 1",
    AFEventParameter.AFEventParamCurrency, "USD");

AppsFlyerLib.Shared.LogEvent(AFEventName.AFEventAddToCart, addToCartEvent);
```

7.x:

```csharp
await AppsFlyerSdk.Default.LogEvent(
    "af_add_to_cart",
    new Dictionary<string, object?>
    {
        ["af_content_id"] = "id 1",
        ["af_currency"] = "USD",
    });
```

No `Context` argument and no `NSDictionary` wrapper. Event names stay under the 45-character limit. See [`LogEvent`](MAUI_API.md#logevent).

## Conversion data

### Android

6.x implemented `IAppsFlyerConversionListener` with four methods:

```csharp
public class AppsFlyerConversionDelegate : Java.Lang.Object, IAppsFlyerConversionListener
{
    public void OnInstallConversionDataLoaded(IDictionary<string, string> data) { /* ... */ }
    public void OnInstallConversionFailure(string error) { /* ... */ }
    public void OnAppOpenAttribution(IDictionary<string, string> data) { /* ... */ }
    public void OnAttributionFailure(string error) { /* ... */ }
}
```

7.x subscribes to events:

```csharp
AppsFlyerSdk.Default.ConversionDataReceived += (_, e) =>
{
    foreach (var kv in e.Data)
        Console.WriteLine($"{kv.Key}={kv.Value}");
};

AppsFlyerSdk.Default.ConversionDataFailed += (_, e) =>
    Console.WriteLine(e.Error ?? e.Message ?? "conversion failed");
```

### iOS

6.x subclassed `AppsFlyerLibDelegate`:

```csharp
public class AppsFlyerConversionDataDelegate : AppsFlyerLibDelegate
{
    public override void OnConversionDataSuccess(NSDictionary conversionInfo) { /* ... */ }
    public override void OnConversionDataFail(NSError error) { /* ... */ }
    public override void OnAppOpenAttribution(NSDictionary attributionData) { /* ... */ }
    public override void OnAppOpenAttributionFailure(NSError error) { /* ... */ }
}
```

7.x uses the same two events as Android, shown above. `Data` is `IReadOnlyDictionary<string, JsonElement>`, so read values with `JsonElement` accessors (`ToString()`, `GetString()`) instead of casting `NSObject` or `string`.

The old `OnAppOpenAttribution` and `OnAttributionFailure` callbacks have no event of their own. Handle that data in `DeepLinkReceived`; see [Deep links](#deep-links).

## Deep links

Handlers run on the native callback thread. Marshal to the main thread before you update UI.

### Android

6.x:

```csharp
// Registered in OnCreate with appsFlyerLib.SubscribeForDeepLink(listener)
public class DeepLinkListener : Java.Lang.Object, IDeepLinkListener
{
    public void OnDeepLinking(DeepLinkResult deepLinkResult)
    {
        Console.WriteLine(deepLinkResult.ToString());
    }
}
```

The `IntentFilter` attributes on `MainActivity` stay as they are. 7.x doesn't change how you declare intent filters.

7.x:

```csharp
AppsFlyerSdk.Default.DeepLinkReceived += (_, e) =>
{
    var dl = e.DeepLink;
    if (dl.Status != DeepLinkStatus.Found || dl.ClickEvent is null)
        return;

    if (dl.ClickEvent.TryGetValue("deep_link_value", out var value))
        Console.WriteLine(value.ToString());
};

await AppsFlyerSdk.Default.RegisterDeepLinkListener(); // before Init
```

`UseAppsFlyer` forwards `OnCreate` and `OnNewIntent` to the SDK. Remove your own forwarding.

### iOS

6.x:

```csharp
public class MyAppsFlyerDeepLinkDelegate : AppsFlyerDeepLinkDelegate
{
    public override void DidResolveDeepLink(AppsFlyerDeepLinkResult result)
    {
        Console.WriteLine(result.deepLink != null ? result.deepLink.toString() : result.status.ToString());
    }
}

// FinishedLaunching
AppsFlyerLib.Shared.DeepLinkDelegate = deepLinkDelegate;
```

7.x uses the same `DeepLinkReceived` handler and `RegisterDeepLinkListener` call as Android, shown above. Keep your Universal Link and URL scheme setup. `UseAppsFlyer` forwards open-URL, continue-user-activity, and scene delegate calls to the SDK.

Read the result through `DeepLink.Status`, `DeepLink.Error`, and the `ClickEvent` dictionary. See [DeepLink model](MAUI_API.md#deeplink-model).

## Other APIs

Most 6.x calls map to a method on `AppsFlyerSdk.Default`. All of them return a `Task`; `await` them. Drop the `Context` or `Application` argument.

| 6.x Android | 6.x iOS | 7.x |
| --- | --- | --- |
| `SetCustomerUserId("id")` | `CustomerUserID = "id"` | [`SetCustomerUserId("id")`](MAUI_API.md#setcustomeruserid) |
| `SetDebugLog(true)` | `IsDebug = true` | [`SetDebug(true)`](MAUI_API.md#setdebug) |
| `GetAppsFlyerUID(context)` | `GetAppsFlyerUID()` | [`GetAppsFlyerUID()`](MAUI_API.md#getappsflyeruid) |
| `SdkVersion` | `SDKVersion` | [`GetSdkVersion()`](MAUI_API.md#getsdkversion) |
| `Stop(true, context)` | `IsStopped = true` | [`Stop(true)`](MAUI_API.md#stop); `Stop(false)` resumes |
| `AnonymizeUser(true)` | `AnonymizeUser = true` | [`AnonymizeUser(true)`](MAUI_API.md#anonymizeuser) |
| `SetMinTimeBetweenSessions(n)` | `MinTimeBetweenSessions = n` | [`SetMinTimeBetweenSessions(n)`](MAUI_API.md#setmintimebetweensessions) |
| `UpdateServerUninstallToken(context, token)` | `RegisterUninstall(NSData)` | [`UpdateUninstallToken(token)`](MAUI_API.md#updateuninstalltoken) |
| `SetConsentData(...)` | `SetConsentData(consent)` | [`SetConsentData(new ConsentData(...))`](MAUI_API.md#setconsentdata) |
| `EnableTCFDataCollection(true)` | `EnableTCFDataCollection(true)` | [`EnableTCFDataCollection(true)`](MAUI_API.md#enabletcfdatacollection) |
| `LogAdRevenue(...)` | `LogAdRevenue(...)` | [`LogAdRevenue(...)`](MAUI_API.md#logadrevenue) |
| `ValidateAndLogInAppPurchase(...)` | `ValidateAndLogInAppPurchase(AFSDKPurchaseDetails, ...)` | [`ValidateAndLogInAppPurchase(new PurchaseDetails { ... })`](MAUI_API.md#validateandloginapppurchase) |
| n/a | `AppInviteOneLinkID = "id"` and `AppsFlyerShareInviteHelper` | [`SetAppInviteOneLink("id")`](MAUI_API.md#setappinviteonelink) and [`GenerateInviteLink(...)`](MAUI_API.md#generateinvitelink) |
| `SetPreinstallAttribution(...)` | n/a | [`Android.SetPreinstallAttribution(...)`](MAUI_API.md#setpreinstallattribution) |
| `DisableAppSetId()` | n/a | [`Android.DisableAppSetId()`](MAUI_API.md#disableappsetid) |

`UpdateUninstallToken` takes the token as a `string`. On iOS, where 6.x took the `NSData` device token, convert the token to a string yourself and confirm uninstall measurement on a device. See [`UpdateUninstallToken`](MAUI_API.md#updateuninstalltoken).

If a 6.x call isn't in the table, search the [API reference](MAUI_API.md) for the method name before you assume it's gone. Two 6.x features have no 7.x equivalent:

- `WaitForCustomerUserId` and `SetCustomerIdAndLogSession` aren't in the plugin. Call `SetCustomerUserId`, then `Start`, from your `SessionReady` handler.
- Unregistering native listeners isn't exposed. Unsubscribe with `-=` on the C# event. See [Not exposed](MAUI_API.md#not-exposed).

## Handle errors

RPC failures throw `AppsFlyerException` with `Kind` (`Protocol` or `Sdk`), `Code`, and `Message`. 6.x had no equivalent, so wrap `Init` at least.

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

## Verify the migration

- Build for both `net10.0-android` and `net10.0-ios26.0`.
- Launch with debug on (`SetDebug(true)`) and confirm `Init`, `SessionReady`, and `Start` in the native logs.
- Trigger a OneLink on a device and confirm `DeepLinkReceived` fires with `Status == Found`.
- Log one event and confirm it in the AppsFlyer dashboard.
- Compare the native SDK versions in your app to what the plugin pins: [iOS](../native/ios/VERSIONS.md) and [Android](UPDATING.md#where-the-versions-live).

## Related

- [API reference](MAUI_API.md)
- [Changelog](../CHANGELOG.md)
- [README](../README.md)

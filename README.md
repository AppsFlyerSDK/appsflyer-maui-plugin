# AppsFlyer MAUI plugin

Official AppsFlyer SDK plugin for .NET MAUI (Android + iOS), built on the SDK 7 RPC bridge.

**Status:** preview. Package IDs: `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS` at `7.0.4-preview`.

Coming from the 6.x Xamarin bindings (`AppsFlyerXamarinBindingAndroid`, `AppsFlyerXamarinBinding`)? Read the [6.x migration guide](docs/MIGRATION_6x.md).

## Requirements

- .NET 10 SDK with MAUI workload
- Android API 23+
- iOS 15.0+ (Swift concurrency; static XCFrameworks)
- Xcode with the matching iOS platform pack (`net10.0-ios26.0` in this tree)

## Quick start

```bash
cp .env.example .env   # set AF_DEV_KEY and AF_APPLE_APP_ID
make run-android       # or: make run-ios
```

## Install

Add the umbrella package to your MAUI app. NuGet pulls `AppsFlyer.Maui.Bindings.Android` and `AppsFlyer.Maui.Bindings.iOS` for the matching platform, so you don't reference them yourself.

```bash
dotnet add package AppsFlyer.Maui --version 7.0.4-preview
```

Or in your `.csproj`:

```xml
<PackageReference Include="AppsFlyer.Maui" Version="7.0.4-preview" />
```

Preview versions need prerelease enabled in your NuGet client. Release candidates (`7.0.4-rc.N`) follow the same ID; see [Releases](#releases).

## Platform groups

The plugin has one shared facade plus two platform facades. The full method list is in the [API reference](docs/MAUI_API.md).

| Group | Access | Examples |
| --- | --- | --- |
| Android and iOS | `AppsFlyerSdk.Default` | `Init`, `Start`, `LogEvent`, `SetCustomerUserId`, `SetConsentData`, `GenerateInviteLink` |
| Android only | `AppsFlyerSdk.Default.Android` | `SetCollectAndroidID`, `DisableAppSetId`, `SetOutOfStore`, `SetPreinstallAttribution`, `LogSession` |
| iOS only | `AppsFlyerSdk.Default.iOS` | `SetDisableCollectASA`, `SetDisableSKAdNetwork`, `SetCurrentDeviceLanguage`, `HandlePushNotification` |

Calling an Android-only member on iOS (or the reverse) throws `PlatformNotSupportedException`.

Platform setup:

- **Android:** the app manifest needs `INTERNET` and `ACCESS_NETWORK_STATE`. Deep links use standard `IntentFilter` attributes on your `MainActivity`. `UseAppsFlyer` forwards `OnCreate` and `OnNewIntent` to the SDK, so you don't add intent handling code.
- **iOS:** `UseAppsFlyer` forwards launch options, open-URL, and continue-user-activity calls (including scene delegate variants) to the SDK. Configure Universal Links and URL schemes in your app as usual.

## Initialize

Register the plugin in `MauiProgram`, then subscribe to events and call `Init`. Call order matters; the [initialization flow](docs/MAUI_API.md#initialization-flow) explains why.

```csharp
using AppsFlyer.Maui;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseAppsFlyer(); // DI + lifecycle hooks; does not init or start
        return builder.Build();
    }
}
```

```csharp
var sdk = AppsFlyerSdk.Default;

sdk.SessionReady += async (_, _) =>
{
    // Collect consent or ATT here if you need it, then start.
    await sdk.Start();
};

await sdk.RegisterDeepLinkListener();                 // before Init, on both platforms
await sdk.Init("YOUR_DEV_KEY", "id1234567890");       // Apple app id is required on iOS
await sdk.SetDebug(true);
await sdk.RegisterConversionListener();               // after Init completes
await sdk.RegisterSessionReadyListener();             // after Init completes
```

`Start` is not chained off `Init`. Call it from the `SessionReady` handler so consent and ATT can run first.

## Log events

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

Pass event names as strings; the plugin has no `AFInAppEventType` constants. Event names are limited to 45 characters. See [`LogEvent`](docs/MAUI_API.md#logevent).

## Conversion data and session events

Subscribe before you call `Init`. A late first subscriber gets the last missed payload for that event, and only that one.

```csharp
AppsFlyerSdk.Default.ConversionDataReceived += (_, e) =>
{
    if (e.Data.TryGetValue("af_status", out var status))
        Console.WriteLine(status);
};

AppsFlyerSdk.Default.ConversionDataFailed += (_, e) =>
    Console.WriteLine(e.Error ?? e.Message ?? "conversion failed");
```

Handlers run on the native callback thread. Marshal to the main thread before you touch UI. All events are listed under [C# events](docs/MAUI_API.md#c-events).

## Deep links

`DeepLinkReceived` carries a `DeepLink` with a `Status` (`Found`, `NotFound`, `Failure`) and a `ClickEvent` dictionary. Read OneLink values by key.

```csharp
AppsFlyerSdk.Default.DeepLinkReceived += (_, e) =>
{
    var dl = e.DeepLink;
    if (dl.Status != DeepLinkStatus.Found || dl.ClickEvent is null)
        return;

    if (dl.ClickEvent.TryGetValue("deep_link_value", out var value))
        Console.WriteLine(value.ToString());
};

await AppsFlyerSdk.Default.RegisterDeepLinkListener();
```

Details and common keys are in [DeepLink model](docs/MAUI_API.md#deeplink-model). To resolve a URL yourself, use [`PerformDeepLinking`](docs/MAUI_API.md#performdeeplinking).

## Native SDK versions

Each plugin release pins one native SDK per platform. The pins live in the repo, so check them against the tag you install.

- **iOS:** [`native/ios/VERSIONS.md`](native/ios/VERSIONS.md) lists AppsFlyerLib and AppsFlyerRPC (`7.0.4` and `7.0.41` today).
- **Android:** the `af-android-sdk`, `af-android-plugin-bridge`, and `af-android-sdk-base` pins are in [Where the versions live](docs/UPDATING.md#where-the-versions-live) (`7.0.4`, `7.0.13`, and `7.0.2` today).

## Releases

- [Changelog](CHANGELOG.md): what changed in each version, including preview and release candidates.
- [Release user manual](docs/RELEASE_USER_MANUAL.md): how maintainers cut a release candidate and what each pipeline stage does.

## Docs

- [API reference](docs/MAUI_API.md)
- [6.x migration guide](docs/MIGRATION_6x.md): move from the Xamarin bindings to `AppsFlyer.Maui`
- [Ship a plugin update](docs/UPDATING.md): architecture, native SDK bumps, schema changes, smoke tests, packing, and the release checklist
- [Release user manual](docs/RELEASE_USER_MANUAL.md): RC pipeline for operators
- [Changelog](CHANGELOG.md)
- [Update the Android native SDK](docs/UPDATING.md#update-the-android-native-sdk)
- [iOS native versions](native/ios/VERSIONS.md)

## License

MIT. See [LICENSE](LICENSE).

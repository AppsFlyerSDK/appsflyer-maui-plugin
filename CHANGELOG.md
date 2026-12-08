# Changelog

All notable changes to the AppsFlyer MAUI plugin (`AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS`) are documented here.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/). All three packages ship with the same version, set in `Directory.Build.props`.

## 7.1.0-rc.1

Release date: *2026-12-08*

- TODO: Add specific changes before merging

## Release channels

- **Preview** (`7.0.4-preview`): the current build. It's the first MAUI plugin on SDK 7 and the API can still change.
- **Release candidates** (`7.0.4-rc.N`, upcoming): the RC pipeline publishes these to NuGet before a production release. Each RC is smoke-tested from the registry. RC versions are never republished; a fix ships as `rc.N+1`. See the [release user manual](docs/RELEASE_USER_MANUAL.md).
- **Stable** (`7.0.4` and later): published after an RC passes QA and the promote PR merges.

## [Unreleased]

### Added

- Deferred deep link manual mode (native SDK 7.1.0): `DisableAutomaticDeferredDeepLink()` before `Init` stops the automatic deferred deep link request, and `PerformDeferredDeepLinking()` sends it when the app is ready, for example after consent. Apps that don't opt in see no change. See [PerformDeferredDeepLinking](docs/MAUI_API.md#performdeferreddeeplinking).
- README sections for install, initialization, events, deep links, platform groups, and native SDK pins.
- [6.x migration guide](docs/MIGRATION_6x.md) with side-by-side Xamarin and MAUI code for Android and iOS.
- [Release user manual](docs/RELEASE_USER_MANUAL.md) for the release candidate pipeline.
- `rc-release` Cursor skill under `.cursor/skills/rc-release/` that maps RC stages to workflow files.

### Changed

- Release candidates use the `7.0.4-rc.N` format on NuGet, ahead of the first RC publish.
- Generated facade methods throw `ArgumentNullException` synchronously, before returning a `Task`, when a required reference-type argument is null. Previously native returned an `INVALID_PARAMETERS` error through the task. A `try/catch (AppsFlyerException)` around `await` no longer catches this case, and `Task.WhenAll` or `ContinueWith` callers see the throw at the call site.
- Lifecycle RPCs (launch data and deep-link collection) wait for the first successful `Init` and then run in call order. Before this change native received them early and dropped the data. If `Init` is never called or never succeeds, these calls stay pending and nothing is logged.
- Caller cancellation returns `OperationCanceledException` immediately, while the 60-second RPC timeout throws `TimeoutException`; in both cases the native call can still run to completion. Both mean "stopped waiting", not "undone". Don't retry `LogEvent`, `LogAdRevenue`, `GenerateInviteLink`, or `Stop` on cancellation or timeout without checking, because the first attempt may still take effect. Later RPCs queue behind a cancelled call until native returns.
- Unknown native events and malformed native event JSON are logged as warnings instead of being dropped silently.

### Fixed

- iOS: `AppsFlyer.Maui.Bindings.iOS` passes `-u _OBJC_CLASS_$__TtC12AppsFlyerRPC18AppsFlyerRPCBridge` to the linker so the static `AppsFlyerRPCBridge` class isn't stripped. Without it the bridge can go missing at runtime. A new RPC release that renames the class or module breaks this flag.
- iOS: `AppsFlyer.Maui.Bindings.iOS` sets `<LinkWithSwiftSystemLibraries>true</LinkWithSwiftSystemLibraries>` on the `AppsFlyerRPC` `NativeReference`, so `Microsoft.iOS.Sdk` links the Swift system libraries transitively in consuming apps.

## [7.0.4-preview]

Preview build. Native SDKs: AppsFlyer Android SDK `7.0.4` (bridge `7.0.13`), AppsFlyer iOS SDK `7.0.4` (RPC `7.0.41`). Pins are tracked in [UPDATING](docs/UPDATING.md#where-the-versions-live) and [`native/ios/VERSIONS.md`](native/ios/VERSIONS.md).

### Added

- `AppsFlyer.Maui` package with `MauiAppBuilder.UseAppsFlyer()` and the `AppsFlyerSdk.Default` facade for Android and iOS, built on the SDK 7 RPC bridge.
- Shared, Android-only (`AppsFlyerSdk.Default.Android`), and iOS-only (`AppsFlyerSdk.Default.iOS`) APIs. See the [API reference](docs/MAUI_API.md).
- C# events: `ConversionDataReceived`, `ConversionDataFailed`, `DeepLinkReceived`, and `SessionReady`.
- `AppsFlyer.Maui.Bindings.Android` (Java shim over `AppsFlyerRpcHandler`) and `AppsFlyer.Maui.Bindings.iOS` (static `AppsFlyerRPC` and `AppsFlyerLib` XCFrameworks).
- Sample app with `make run-android`, `make run-ios`, `make smoke-android`, and `make smoke-ios`.
- Targets: `net10.0`, `net10.0-android`, and `net10.0-ios26.0`. Android API 23+ and iOS 15.0+.

### Changed

- This plugin replaces the 6.x Xamarin bindings (`AppsFlyerXamarinBindingAndroid`, `AppsFlyerXamarinBinding`). The API isn't source compatible; see the [migration guide](docs/MIGRATION_6x.md).

[Unreleased]: https://github.com/AppsFlyerSDK/appsflyer-maui-plugin/compare/7.0.4-preview...HEAD
[7.0.4-preview]: https://github.com/AppsFlyerSDK/appsflyer-maui-plugin/releases/tag/7.0.4-preview

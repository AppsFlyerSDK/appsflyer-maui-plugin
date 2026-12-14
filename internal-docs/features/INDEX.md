# AppsFlyer .NET MAUI Plugin — Feature Catalog Index

66 catalogued features across 6 categories. See `DIAGRAM.md` for the dependency and first-launch diagrams and the dependency table, and `TEMPLATE.md` for the entry format.

> **Verification status:** Every entry was built on **2026-12-14** from the `development` branch (plugin `7.0.4-preview`, RPC schema 1.3.1) by reading the C# API (`src/AppsFlyer.Maui`), the generated facades and wire map (`src/AppsFlyer.Maui/Generated`), the Android Java shim (`native/android/shim`), the binding projects (`src/AppsFlyer.Maui.Bindings.*`), the RPC schema, the code generator, the tests, the samples and the CI workflows. Call chains stop at the closed-source native RPC layers (`af-android-plugin-bridge` on Android, `AppsFlyerRPC` on iOS); the wire-method to native-SDK mapping beyond that point comes from `schema/appsflyer-plugins-rpc-schema.json`. `last_verified` records a source audit, not proof of device behavior; each entry's Tests and Known Limitations sections name the coverage gaps. Business Purpose sections were not enriched from Notion or Jira.

---

## sdkCore

SDK lifecycle, the C#-to-native JSON-RPC transport, native event routing, the MAUI host integration and low-level SDK configuration.

| ID | Name | Status | Platform |
|----|------|--------|----------|
| [F-001](F-001-sdk-initialization.md) | SDK Initialization | active | both |
| [F-002](F-002-sdk-start.md) | SDK Start (Launch and Sessions) | active | both |
| [F-003](F-003-rpc-transport.md) | C# to Native JSON-RPC Transport | active | both |
| [F-004](F-004-native-event-routing.md) | Native-to-C# Event Routing and Replay | active | both |
| [F-005](F-005-plugin-metadata.md) | Plugin Metadata Reporting (setPluginInfo) | active | both |
| [F-006](F-006-maui-host-integration.md) | MAUI Host Integration and Lifecycle Queue (UseAppsFlyer) | active | both |
| [F-007](F-007-stop-sdk.md) | Stop / Resume SDK | active | both |
| [F-008](F-008-session-ready-listener.md) | Session-Ready Listener | active | both |
| [F-009](F-009-sdk-version.md) | Native SDK Version Retrieval | active | both |
| [F-010](F-010-debug-logging.md) | Debug Logging and Log Level | active | both |
| [F-011](F-011-custom-host.md) | Custom Host Configuration | active | both |
| [F-012](F-012-min-time-between-sessions.md) | Minimum Time Between Sessions | active | both |
| [F-013](F-013-android-manual-session.md) | Android Manual Session Logging | active | android |
| [F-014](F-014-android-launcher-activity-data.md) | Android Launcher Activity Data Collection | active | android |
| [F-015](F-015-error-model.md) | Error Model (AppsFlyerException) | active | both |

## privacyAndIdentity

User and device identity, consent, privacy opt-outs and partner data sharing.

| ID | Name | Status | Platform |
|----|------|--------|----------|
| [F-016](F-016-customer-user-id.md) | Customer User ID | active | both |
| [F-017](F-017-appsflyer-uid.md) | AppsFlyer UID | active | both |
| [F-018](F-018-custom-install-id.md) | Custom Install ID | active | both |
| [F-019](F-019-tcf-data-collection.md) | TCF Consent Data Collection | active | both |
| [F-020](F-020-manual-consent.md) | Manual Consent (GDPR / DMA) | active | both |
| [F-021](F-021-anonymize-user.md) | Anonymize User | active | both |
| [F-022](F-022-user-pii.md) | User PII (Email, Phone, Name, Facebook Login) | active | both |
| [F-023](F-023-advertising-id-opt-out.md) | Advertising ID Opt-Out | active | both |
| [F-024](F-024-android-device-identifiers.md) | Android Device Identifiers (Android ID, IMEI, OAID) | active | android |
| [F-025](F-025-android-network-data-opt-out.md) | Android Network Data Opt-Out | active | android |
| [F-026](F-026-android-app-set-id-opt-out.md) | Android App Set ID Opt-Out | active | android |
| [F-027](F-027-ios-device-data-controls.md) | iOS Device Data Controls (IDFV, Device Name) | active | ios |
| [F-028](F-028-partner-sharing-filter.md) | Partner Sharing Filter | active | both |
| [F-029](F-029-partner-data.md) | Partner Data | active | both |

## measurement

In-app events, revenue, uninstall and push measurement, and platform-specific attribution inputs.

| ID | Name | Status | Platform |
|----|------|--------|----------|
| [F-030](F-030-in-app-events.md) | In-App Events | active | both |
| [F-031](F-031-ad-revenue.md) | Ad Revenue | active | both |
| [F-032](F-032-currency-code.md) | Currency Code | active | both |
| [F-033](F-033-additional-data.md) | Additional Custom Data | active | both |
| [F-034](F-034-location-logging.md) | Location Logging | active | both |
| [F-035](F-035-uninstall-measurement.md) | Uninstall Measurement | active | both |
| [F-036](F-036-push-notification-measurement.md) | Push Notification Measurement | active | both |
| [F-037](F-037-android-out-of-store.md) | Android Out-of-Store Source | active | android |
| [F-038](F-038-android-preinstall.md) | Android Preinstall Attribution | active | android |
| [F-039](F-039-android-is-update.md) | Android Update Flag | active | android |
| [F-040](F-040-android-app-id-override.md) | Android App ID Override | active | android |
| [F-041](F-041-android-attribution-id.md) | Android Attribution ID | active | android |
| [F-042](F-042-apple-ads-attribution-opt-out.md) | Apple Ads Attribution Opt-Out | active | ios |
| [F-043](F-043-skadnetwork-opt-out.md) | SKAdNetwork Opt-Out | active | ios |
| [F-044](F-044-ios-device-language.md) | iOS Device Language | active | ios |

## purchaseValidation

Server-side purchase validation.

| ID | Name | Status | Platform |
|----|------|--------|----------|
| [F-045](F-045-validate-and-log-purchase.md) | Validate and Log In-App Purchase | active | both |
| [F-046](F-046-ios-receipt-validation-sandbox.md) | iOS Receipt Validation Sandbox | active | ios |

## deepLinking

Conversion data, Unified Deep Linking, deep-link configuration, invites and cross-promotion.

| ID | Name | Status | Platform |
|----|------|--------|----------|
| [F-047](F-047-conversion-data.md) | Conversion Data (Install Attribution Callback) | active | both |
| [F-048](F-048-unified-deep-linking.md) | Unified Deep Linking (UDL) | active | both |
| [F-049](F-049-ios-deep-link-forwarding.md) | iOS URL and User-Activity Forwarding | active | ios |
| [F-050](F-050-manual-deferred-deep-linking.md) | Manual Deferred Deep Linking | active | both |
| [F-051](F-051-perform-deep-linking.md) | Perform Deep Linking (Manual URL Resolution) | active | both |
| [F-052](F-052-deep-link-timeout.md) | Deep Link Timeout | active | both |
| [F-053](F-053-resolve-deep-link-urls.md) | Resolve Wrapped Deep Link URLs | active | both |
| [F-054](F-054-append-deep-link-parameters.md) | Append Parameters to Deep Link URLs | active | both |
| [F-055](F-055-push-deep-link-path.md) | Push Notification Deep Link Path | active | both |
| [F-056](F-056-facebook-deferred-app-links.md) | Facebook Deferred App Links | active | both |
| [F-057](F-057-onelink-custom-domains.md) | OneLink Custom Domains | active | both |
| [F-058](F-058-app-invite-onelink.md) | App Invite OneLink Template | active | both |
| [F-059](F-059-invite-link-generation.md) | Invite Link Generation | active | both |
| [F-060](F-060-invite-logging.md) | Invite Logging | active | both |
| [F-061](F-061-cross-promotion.md) | Cross-Promotion | active | both |

## buildAndPackaging

Code generation, native bindings, NuGet packaging, release pipeline and test harness.

| ID | Name | Status | Platform |
|----|------|--------|----------|
| [F-062](F-062-rpc-schema-codegen.md) | RPC Schema and Facade Code Generation | active | both |
| [F-063](F-063-android-binding-shim.md) | Android Binding and Java Shim | active | android |
| [F-064](F-064-ios-binding-xcframeworks.md) | iOS Binding and Static XCFrameworks | active | ios |
| [F-065](F-065-nuget-packaging-release.md) | NuGet Packaging and Release Pipeline | active | both |
| [F-066](F-066-samples-smoke-e2e.md) | Samples, Smoke and E2E Harness | active | both |

---

## Public API → Feature

Every public C# member of `AppsFlyer.Maui`, with its schema method and per-platform wire name. A dash means the platform has no wire method and the call throws `PlatformNotSupportedException` there.

| C# API | Schema method | Android wire | iOS wire | Feature |
|--------|---------------|--------------|----------|---------|
| `Default.AddPushNotificationDeepLinkPath` | `addPushNotificationDeepLinkPath` | `addPushNotificationDeepLinkPath` | `addPushNotificationDeepLinkPath` | [F-055](F-055-push-deep-link-path.md) |
| `Default.AnonymizeUser` | `anonymizeUser` | `anonymizeUser` | `anonymizeUser` | [F-021](F-021-anonymize-user.md) |
| `Default.AppendParametersToDeepLinkingURL` | `appendParametersToDeepLinkingURL` | `appendParametersToDeepLinkingURL` | `appendParametersToDeepLinkingURL` | [F-054](F-054-append-deep-link-parameters.md) |
| `Default.ClearUserPii` | `clearUserPii` | `clearUserPii` | `clearUserPii` | [F-022](F-022-user-pii.md) |
| `Default.DisableAutomaticDeferredDeepLink` | `disableAutomaticDeferredDeepLink` | `disableAutomaticDeferredDeepLink` | `disableAutomaticDeferredDeepLink` | [F-050](F-050-manual-deferred-deep-linking.md) |
| `Default.EnableFacebookDeferredApplinks` | `enableFacebookDeferredApplinks` | `enableFacebookDeferredApplinks` | `enableFacebookDeferredApplinks` | [F-056](F-056-facebook-deferred-app-links.md) |
| `Default.EnableTCFDataCollection` | `enableTCFDataCollection` | `enableTCFDataCollection` | `enableTCFDataCollection` | [F-019](F-019-tcf-data-collection.md) |
| `Default.GenerateInviteLink` | `generateInviteLink` | `generateInviteLink` | `generateInviteLink` | [F-059](F-059-invite-link-generation.md) |
| `Default.GetAppsFlyerUID` | `getAppsFlyerUID` | `getAppsFlyerUID` | `getAppsFlyerUID` | [F-017](F-017-appsflyer-uid.md) |
| `Default.GetHostName` | `getHostName` | `getHostName` | `getHostName` | [F-011](F-011-custom-host.md) |
| `Default.GetHostPrefix` | `getHostPrefix` | `getHostPrefix` | `getHostPrefix` | [F-011](F-011-custom-host.md) |
| `Default.GetSdkVersion` | `getSdkVersion` | `getSdkVersion` | `getSdkVersion` | [F-009](F-009-sdk-version.md) |
| `Default.Init` | `init` | `init` | `initialize` | [F-001](F-001-sdk-initialization.md) |
| `Default.IsSessionReady` | `isSessionReady` | `isSessionReady` | `isSessionReady` | [F-008](F-008-session-ready-listener.md) |
| `Default.IsStopped` | `isStopped` | `isStopped` | `isStopped` | [F-007](F-007-stop-sdk.md) |
| `Default.LogAdRevenue` | `logAdRevenue` | `logAdRevenue` | `logAdRevenue` | [F-031](F-031-ad-revenue.md) |
| `Default.LogAndOpenStore` | `logAndOpenStore` | `logAndOpenStore` | `logAndOpenStore` | [F-061](F-061-cross-promotion.md) |
| `Default.LogCrossPromoteImpression` | `logCrossPromoteImpression` | `logCrossPromoteImpression` | `logCrossPromoteImpression` | [F-061](F-061-cross-promotion.md) |
| `Default.LogEvent` | `logEvent` | `logEvent` | `logEvent` | [F-030](F-030-in-app-events.md) |
| `Default.LogInvite` | `logInvite` | `logInvite` | `logInvite` | [F-060](F-060-invite-logging.md) |
| `Default.LogLocation` | `logLocation` | `logLocation` | `logLocation` | [F-034](F-034-location-logging.md) |
| `Default.PerformDeepLinking` | `performDeepLinking` | `performDeepLinking` | `performDeepLinking` | [F-051](F-051-perform-deep-linking.md) |
| `Default.PerformDeferredDeepLinking` | `performDeferredDeepLinking` | `performDeferredDeepLinking` | `performDeferredDeepLinking` | [F-050](F-050-manual-deferred-deep-linking.md) |
| `Default.RegisterConversionListener` | `registerConversionListener` | `registerConversionListener` | `registerConversionListener` | [F-047](F-047-conversion-data.md) |
| `Default.RegisterDeepLinkListener` | `registerDeepLinkListener` | `subscribeForDeepLink` | `registerDeeplinkListener` | [F-048](F-048-unified-deep-linking.md) |
| `Default.RegisterSessionReadyListener` | `registerSessionReadyListener` | `registerSessionReadyListener` | `registerSessionReadyListener` | [F-008](F-008-session-ready-listener.md) |
| `Default.SetAdditionalData` | `setAdditionalData` | `setAdditionalData` | `setAdditionalData` | [F-033](F-033-additional-data.md) |
| `Default.SetAppInviteOneLink` | `setAppInviteOneLink` | `setAppInviteOneLink` | `setAppInviteOneLink` | [F-058](F-058-app-invite-onelink.md) |
| `Default.SetConsentData` | `setConsentData` | `setConsentData` | `setConsentData` | [F-020](F-020-manual-consent.md) |
| `Default.SetCurrencyCode` | `setCurrencyCode` | `setCurrencyCode` | `setCurrencyCode` | [F-032](F-032-currency-code.md) |
| `Default.SetCustomerUserId` | `setCustomerUserId` | `setCustomerUserId` | `setCustomerUserId` | [F-016](F-016-customer-user-id.md) |
| `Default.SetDebug` | `enableDebug` | `isDebug` | `isDebug` | [F-010](F-010-debug-logging.md) |
| `Default.SetDeepLinkTimeout` | `setDeepLinkTimeout` | `setDeepLinkTimeout` | `setDeepLinkTimeout` | [F-052](F-052-deep-link-timeout.md) |
| `Default.SetDisableAdvertisingIdentifiers` | `setDisableAdvertisingIdentifiers` | `setDisableAdvertisingIdentifiers` | `setDisableAdvertisingIdentifiers` | [F-023](F-023-advertising-id-opt-out.md) |
| `Default.SetHost` | `setHost` | `setHost` | `setHost` | [F-011](F-011-custom-host.md) |
| `Default.SetInstallId` | `setInstallId` | `setInstallId` | `setInstallId` | [F-018](F-018-custom-install-id.md) |
| `Default.SetMinTimeBetweenSessions` | `setMinTimeBetweenSessions` | `setMinTimeBetweenSessions` | `setMinTimeBetweenSessions` | [F-012](F-012-min-time-between-sessions.md) |
| `Default.SetOneLinkCustomDomain` | `setOneLinkCustomDomain` | `setOneLinkCustomDomain` | `setOneLinkCustomDomain` | [F-057](F-057-onelink-custom-domains.md) |
| `Default.SetPartnerData` | `setPartnerData` | `setPartnerData` | `setPartnerData` | [F-029](F-029-partner-data.md) |
| `Default.SetResolveDeepLinkURLs` | `setResolveDeepLinkURLs` | `setResolveDeepLinkURLs` | `setResolveDeepLinkURLs` | [F-053](F-053-resolve-deep-link-urls.md) |
| `Default.SetSharingFilterForPartners` | `setSharingFilterForPartners` | `setSharingFilterForPartners` | `setSharingFilterForPartners` | [F-028](F-028-partner-sharing-filter.md) |
| `Default.SetUserEmail` | `setUserEmail` | `setUserEmail` | `setUserEmail` | [F-022](F-022-user-pii.md) |
| `Default.SetUserFbLoginId` | `setUserFbLoginId` | `setUserFbLoginId` | `setUserFbLoginId` | [F-022](F-022-user-pii.md) |
| `Default.SetUserFirstName` | `setUserFirstName` | `setUserFirstName` | `setUserFirstName` | [F-022](F-022-user-pii.md) |
| `Default.SetUserLastName` | `setUserLastName` | `setUserLastName` | `setUserLastName` | [F-022](F-022-user-pii.md) |
| `Default.SetUserPhone` | `setUserPhone` | `setUserPhone` | `setUserPhone` | [F-022](F-022-user-pii.md) |
| `Default.Start` | `start` | `start` | `start` | [F-002](F-002-sdk-start.md) |
| `Default.Stop` | `stop` | `stop` | `stop` | [F-007](F-007-stop-sdk.md) |
| `Default.UpdateUninstallToken` | `updateServerUninstallToken` | `updateServerUninstallToken` | `registerUninstall` | [F-035](F-035-uninstall-measurement.md) |
| `Default.ValidateAndLogInAppPurchase` | `validateAndLogInAppPurchase` | `validateAndLogInAppPurchase` | `validateAndLogInAppPurchase` | [F-045](F-045-validate-and-log-purchase.md) |
| `Default.Android.DisableAppSetId` | `disableAppSetId` | `disableAppSetId` | `—` | [F-026](F-026-android-app-set-id-opt-out.md) |
| `Default.Android.GetAttributionId` | `getAttributionId` | `getAttributionId` | `—` | [F-041](F-041-android-attribution-id.md) |
| `Default.Android.GetOutOfStore` | `getOutOfStore` | `getOutOfStore` | `—` | [F-037](F-037-android-out-of-store.md) |
| `Default.Android.IsPreInstalledApp` | `isPreInstalledApp` | `isPreInstalledApp` | `—` | [F-038](F-038-android-preinstall.md) |
| `Default.Android.LogSession` | `logSession` | `logSession` | `—` | [F-013](F-013-android-manual-session.md) |
| `Default.Android.SendPushNotificationData` | `sendPushNotificationData` | `sendPushNotificationData` | `—` | [F-036](F-036-push-notification-measurement.md) |
| `Default.Android.SetAndroidIdData` | `setAndroidIdData` | `setAndroidIdData` | `—` | [F-024](F-024-android-device-identifiers.md) |
| `Default.Android.SetAppId` | `setAppId` | `setAppId` | `—` | [F-040](F-040-android-app-id-override.md) |
| `Default.Android.SetCollectAndroidID` | `setCollectAndroidID` | `setCollectAndroidID` | `—` | [F-024](F-024-android-device-identifiers.md) |
| `Default.Android.SetDisableNetworkData` | `setDisableNetworkData` | `setDisableNetworkData` | `—` | [F-025](F-025-android-network-data-opt-out.md) |
| `Default.Android.SetImeiData` | `setImeiData` | `setImeiData` | `—` | [F-024](F-024-android-device-identifiers.md) |
| `Default.Android.SetIsUpdate` | `setIsUpdate` | `setIsUpdate` | `—` | [F-039](F-039-android-is-update.md) |
| `Default.Android.SetLogLevel` | `setLogLevel` | `setLogLevel` | `—` | [F-010](F-010-debug-logging.md) |
| `Default.Android.SetOaidData` | `setOaidData` | `setOaidData` | `—` | [F-024](F-024-android-device-identifiers.md) |
| `Default.Android.SetOutOfStore` | `setOutOfStore` | `setOutOfStore` | `—` | [F-037](F-037-android-out-of-store.md) |
| `Default.Android.SetPreinstallAttribution` | `setPreinstallAttribution` | `setPreinstallAttribution` | `—` | [F-038](F-038-android-preinstall.md) |
| `Default.iOS.HandlePushNotification` | `handlePushNotification` | `—` | `handlePushNotification` | [F-036](F-036-push-notification-measurement.md) |
| `Default.iOS.SetCurrentDeviceLanguage` | `setCurrentDeviceLanguage` | `—` | `setCurrentDeviceLanguage` | [F-044](F-044-ios-device-language.md) |
| `Default.iOS.SetDisableAppleAdsAttribution` | `setDisableAppleAdsAttribution` | `—` | `setDisableAppleAdsAttribution` | [F-042](F-042-apple-ads-attribution-opt-out.md) |
| `Default.iOS.SetDisableCollectASA` | `setDisableCollectASA` | `—` | `setDisableCollectASA` | [F-042](F-042-apple-ads-attribution-opt-out.md) |
| `Default.iOS.SetDisableIDFVCollection` | `setDisableIDFVCollection` | `—` | `setDisableIDFVCollection` | [F-027](F-027-ios-device-data-controls.md) |
| `Default.iOS.SetDisableSKAdNetwork` | `setDisableSKAdNetwork` | `—` | `setDisableSKAdNetwork` | [F-043](F-043-skadnetwork-opt-out.md) |
| `Default.iOS.SetFacebookDeferredAppLink` | `setFacebookDeferredAppLink` | `—` | `setFacebookDeferredAppLink` | [F-056](F-056-facebook-deferred-app-links.md) |
| `Default.iOS.SetShouldCollectDeviceName` | `setShouldCollectDeviceName` | `—` | `setShouldCollectDeviceName` | [F-027](F-027-ios-device-data-controls.md) |
| `Default.iOS.SetUseReceiptValidationSandbox` | `setUseReceiptValidationSandbox` | `—` | `setUseReceiptValidationSandbox` | [F-046](F-046-ios-receipt-validation-sandbox.md) |
| `Default.iOS.SetUseUninstallSandbox` | `setUseUninstallSandbox` | `—` | `setUseUninstallSandbox` | [F-035](F-035-uninstall-measurement.md) |

Other public API:

| API | Feature |
|-----|---------|
| `MauiAppBuilder.UseAppsFlyer()` | [F-006](F-006-maui-host-integration.md) |
| `AppsFlyerSdk.Default`, `.Android`, `.iOS` | [F-001](F-001-sdk-initialization.md) |
| event `ConversionDataReceived` | [F-047](F-047-conversion-data.md) |
| event `ConversionDataFailed` | [F-047](F-047-conversion-data.md) |
| event `DeepLinkReceived` | [F-048](F-048-unified-deep-linking.md) |
| event `SessionReady` | [F-008](F-008-session-ready-listener.md) |
| `AppsFlyerException`, `AppsFlyerExceptionKind` | [F-015](F-015-error-model.md) |
| `ConsentData` | [F-020](F-020-manual-consent.md) |
| `InviteLinkOptions` | [F-059](F-059-invite-link-generation.md) |
| `PurchaseDetails` | [F-045](F-045-validate-and-log-purchase.md) |
| `DeepLink`, `DeepLinkStatus`, `DeepLinkEventArgs` | [F-048](F-048-unified-deep-linking.md) |

`Default` is `AppsFlyerSdk.Default`. All facades also take an optional `CancellationToken`.

### Internal RPCs (called by the plugin, not by apps)

| Schema method | Called from | Feature |
|---------------|-------------|---------|
| `setPluginInfo` | `AppsFlyerSdk.InitCoreAsync` | [F-005](F-005-plugin-metadata.md) |
| `collectDataFromLauncherActivity` | `UseAppsFlyer` Android `OnCreate` / `OnNewIntent` | [F-014](F-014-android-launcher-activity-data.md) |
| `handleLaunchOptions` | `UseAppsFlyer` iOS `FinishedLaunching` | [F-049](F-049-ios-deep-link-forwarding.md) |
| `handleOpenUrl` | `UseAppsFlyer` iOS `OpenUrl` / scene URL hooks | [F-049](F-049-ios-deep-link-forwarding.md) |
| `continueUserActivity` | `UseAppsFlyer` iOS user-activity hooks | [F-049](F-049-ios-deep-link-forwarding.md) |

### Schema methods with no facade

Listed in `NotExposed` in `tools/RpcCodegen/Program.cs`. They have `RpcMap` entries but no C# method:

- `handleOpenURL` (Android: —, iOS: `handleOpenURL`)
- `onPause` (Android: `onPause`, iOS: —)
- `unregisterConversionListener` (Android: `unregisterConversionListener`, iOS: —)
- `unregisterDeepLinkListener` (Android: `unsubscribeForDeepLink`, iOS: —)
- `unregisterSessionReadyListener` (Android: `unregisterSessionReadyListener`, iOS: `unregisterSessionReadyListener`)

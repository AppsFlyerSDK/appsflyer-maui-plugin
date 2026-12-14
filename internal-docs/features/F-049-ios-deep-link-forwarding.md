---
id: F-049
name: iOS URL and User-Activity Forwarding
type: deepLinking
platform: ios
status: active
last_verified: 2026-12-14
depends_on: [F-001, F-006]
---

## Business Purpose
Forwards custom-scheme URLs, Universal Links and launch options from the MAUI iOS lifecycle to native, which is how iOS direct deep links reach UDL.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Automatically from `UseAppsFlyer()` iOS hooks (`FinishedLaunching`, `OpenUrl`, `SceneWillConnect`, `SceneOpenUrl`, `ContinueUserActivity`, `SceneContinueUserActivity`); runs only after the first successful `Init`. Internal; not callable by apps.

---

## Call Chain
```
AppsFlyerSdk.Default.iOS.HandleOpenUrl(url, options?)
    [src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs: HandleOpenUrl]
  → RpcBridge.InvokeAsync("handleOpenUrl", …)
      Android: no wire name → PlatformNotSupportedException
      iOS wire:     handleOpenUrl {options, url}

AppsFlyerSdk.Default.iOS.ContinueUserActivity(url, activityType?)
    [src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs: ContinueUserActivity]
  → RpcBridge.InvokeAsync("continueUserActivity", …)
      Android: no wire name → PlatformNotSupportedException
      iOS wire:     continueUserActivity {activityType, url}

AppsFlyerSdk.Default.iOS.HandleLaunchOptions(launchOptions?)
    [src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs: HandleLaunchOptions]
  → RpcBridge.InvokeAsync("handleLaunchOptions", …)
      Android: no wire name → PlatformNotSupportedException
      iOS wire:     handleLaunchOptions {launchOptions}

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
             [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | `HandleOpenUrl` (internal, generated) |
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | `ContinueUserActivity` (internal, generated) |
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | `HandleLaunchOptions` (internal, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `HandleOpenUrl(string url, IReadOnlyDictionary<string, object?>? options = null)`; `ContinueUserActivity(string url, string? activityType = null)`; `HandleLaunchOptions(IReadOnlyDictionary<string, object?>? launchOptions = null)`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcResolverTests.cs` `ForPlatform_returns_null_for_unsupported_platform_or_missing_method` (`handleLaunchOptions`). Lifecycle forwarding is not unit tested; E2E phase_2 / phase_3 on iOS cover it.

---

## Known Limitations
- The schema has both `handleOpenURL` (not exposed) and `handleOpenUrl` (used). Only `NSUserActivity.WebPageUrl` is forwarded; activities without a web URL are ignored.
- Apps that handle URLs themselves without `UseAppsFlyer()` have no public API to forward them.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F049["F-049 · iOS URL and User-Activity Forwarding"]:::deepLinking
    F001["F-001 · SDK Initialization"]:::sdkCore
    F006["F-006 · MAUI Host Integration and Lifecycle Queue (UseAppsFlyer)"]:::sdkCore
    F049 -->|"depends on"| F001
    F049 -->|"depends on"| F006
    classDef deepLinking fill:#E64980,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

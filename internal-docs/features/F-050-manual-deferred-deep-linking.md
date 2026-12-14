---
id: F-050
name: Manual Deferred Deep Linking
type: deepLinking
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-048]
---

## Business Purpose
Lets the app hold the deferred deep link request until it is ready (for example after a consent screen), then send it.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
`DisableAutomaticDeferredDeepLink()` before `Init`; `PerformDeferredDeepLinking()` when ready, after `Start`. The result arrives on `DeepLinkReceived`.

---

## Call Chain
```
AppsFlyerSdk.Default.DisableAutomaticDeferredDeepLink()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: DisableAutomaticDeferredDeepLink]
  → RpcBridge.InvokeAsync("disableAutomaticDeferredDeepLink", …)
      Android wire: disableAutomaticDeferredDeepLink
      iOS wire:     disableAutomaticDeferredDeepLink

AppsFlyerSdk.Default.PerformDeferredDeepLinking()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: PerformDeferredDeepLinking]
  → RpcBridge.InvokeAsync("performDeferredDeepLinking", …)
      Android wire: performDeferredDeepLinking
      iOS wire:     performDeferredDeepLinking

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → Android: AndroidRpcTransport → AndroidRpcExecutor (serial) → AppsFlyerMauiShim.executeJson
             → AppsFlyerRpcHandler.execute    [src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java]
  → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
             [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `DisableAutomaticDeferredDeepLink` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `PerformDeferredDeepLinking` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `DisableAutomaticDeferredDeepLink()`; `PerformDeferredDeepLinking()`. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
No unit test. E2E `.af-e2e/test-plan.json` phase_1 `ddl_manual_no_auto_request`, `ddl_manual_perform_called`. Called by `samples/shared/QaRunner.cs`.

---

## Known Limitations
- `docs/MAUI_API.md` and `CHANGELOG.md` say this needs native SDK 7.1.0, but the pinned natives are Android `af-android-sdk` 7.0.4 / bridge 7.0.13 and iOS AppsFlyerLib 7.0.4 / AppsFlyerRPC 7.0.41. Native may answer METHOD_NOT_FOUND (an `AppsFlyerException`) until the pins move. Needs verification.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F050["F-050 · Manual Deferred Deep Linking"]:::deepLinking
    F048["F-048 · Unified Deep Linking (UDL)"]:::deepLinking
    F050 -->|"depends on"| F048
    classDef deepLinking fill:#E64980,color:#fff
```

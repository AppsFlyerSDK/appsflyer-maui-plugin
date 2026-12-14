---
id: F-048
name: Unified Deep Linking (UDL)
type: deepLinking
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003, F-004]
---

## Business Purpose
Delivers direct and deferred deep links through one callback, so the app can route users to in-app content.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Register before `Start`. Fires for deferred deep links on first launch and for direct deep links on every link open.

---

## Call Chain
```
AppsFlyerSdk.Default.RegisterDeepLinkListener()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: RegisterDeepLinkListener]
  → RpcBridge.InvokeAsync("registerDeepLinkListener", …)
      Android wire: subscribeForDeepLink
      iOS wire:     registerDeeplinkListener

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → Android: AndroidRpcTransport → AndroidRpcExecutor (serial) → AppsFlyerMauiShim.executeJson
             → AppsFlyerRpcHandler.execute    [src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java]
  → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
             [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

Related public API: event `DeepLinkReceived` (`DeepLinkEventArgs.DeepLink`); `DeepLink` (`Status`, `Error`, `ClickEvent`); `DeepLinkStatus`.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `RegisterDeepLinkListener` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `RegisterDeepLinkListener()`. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/FacadePayloadTests.cs` `RegisterDeepLinkListener_uses_platform_wire`; `tests/AppsFlyer.Maui.Tests/DeepLinkParsingTests.cs` (all: Android JSON-string `deepLink`, iOS object, `clickEvent` alias, `is_deferred` handling, status spellings, missing data → `Failure`); `tests/AppsFlyer.Maui.Tests/EventPipelineTests.cs`. E2E `.af-e2e/test-plan.json` phase_1 `on_deep_linking_callback`, phase_2 / phase_3 `deeplink_found`.

---

## Known Limitations
- Wire names differ: `subscribeForDeepLink` on Android, `registerDeeplinkListener` on iOS; the event is `onDeepLinking` on Android and `onDeepLinkReceived` on iOS.
- No public unregister (`unregisterDeepLinkListener` is `NotExposed`).
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F048["F-048 · Unified Deep Linking (UDL)"]:::deepLinking
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F004["F-004 · Native-to-C# Event Routing and Replay"]:::sdkCore
    F048 -->|"depends on"| F003
    F048 -->|"depends on"| F004
    classDef deepLinking fill:#E64980,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

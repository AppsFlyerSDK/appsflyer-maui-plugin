---
id: F-002
name: SDK Start (Launch and Sessions)
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-001, F-003]
---

## Business Purpose
Sends the launch / session request that produces install and re-engagement attribution. Without it no install is measured and conversion data and deferred deep links never arrive.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
After `Init` and after listeners are registered, once per app start. The native SDK tracks later foreground sessions on its own.

---

## Call Chain
```
AppsFlyerSdk.Default.Start(awaitResponse?)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: Start]
  → RpcBridge.InvokeAsync("start", …)
      Android wire: start {awaitResponse}
      iOS wire:     start {awaitResponse}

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `Start` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `Start(bool awaitResponse = false)`. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). `awaitResponse: true` asks native to complete the RPC only after the launch HTTP response; the default `false` completes when native has accepted the request. Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcBridgeTests.cs` uses `Start` as the sample facade for request IDs, SDK error mapping, timeout, cancellation and unsupported-platform cases (`Request_ids_count_up_from_maui_0`, `Android_sdk_error_fixture_maps_to_AppsFlyerException`, `Caller_cancellation_throws_OperationCanceledException_not_timeout`, `Hanging_transport_without_caller_cancellation_throws_TimeoutException`, `Bridge_without_native_transport_constructs_and_fails_calls_with_PlatformNotSupportedException`). E2E `.af-e2e/test-plan.json` phase_1 and phase_3 `sdk_started`, `http_200_count`.

---

## Known Limitations
- The plugin does not enforce `Init` before `Start`; calling `Start` first is passed to native, which rejects or ignores it depending on the native SDK.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F002["F-002 · SDK Start (Launch and Sessions)"]:::sdkCore
    F001["F-001 · SDK Initialization"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F002 -->|"depends on"| F001
    F002 -->|"depends on"| F003
    classDef sdkCore fill:#4C6EF5,color:#fff
```

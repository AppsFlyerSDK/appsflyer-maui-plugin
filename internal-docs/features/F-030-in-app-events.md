---
id: F-030
name: In-App Events
type: measurement
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Records in-app events (purchases, registrations, custom events) with values. This is the core measurement API after install attribution.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
After `Start`. Events before `Start` are queued or dropped by native depending on version.

---

## Call Chain
```
AppsFlyerSdk.Default.LogEvent(eventName, eventValues?, awaitResponse?)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: LogEvent]
  → RpcBridge.InvokeAsync("logEvent", …)
      Android wire: logEvent {awaitResponse, eventName, eventValues}
      iOS wire:     logEvent {awaitResponse, eventName, eventValues}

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `LogEvent` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `LogEvent(string eventName, IReadOnlyDictionary<string, object?>? eventValues = null, bool awaitResponse = false)`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). `awaitResponse: true` waits for the native HTTP outcome; the default completes once native accepted the event. Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcBridgeTests.cs` `Ios_flat_errorCode_maps_to_AppsFlyerException`, `Ios_flat_string_errorCode_maps_to_AppsFlyerException`, `Sdk_failure_without_int_code_maps_message_and_null_code` (error shapes from `logEvent`). `tests/AppsFlyer.Maui.Tests/LocaleSafeJsonNumberTests.cs` (event values are written with invariant decimals). E2E `.af-e2e/test-plan.json` phase_1 events and phase_4 custom parameters.

---

## Known Limitations
- `eventValues` is `IReadOnlyDictionary<string, object?>` converted by `RpcJson.Node`; unsupported value types are converted by the JSON writer, and non-finite doubles become 0.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F030["F-030 · In-App Events"]:::measurement
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F030 -->|"depends on"| F003
    classDef measurement fill:#E8590C,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

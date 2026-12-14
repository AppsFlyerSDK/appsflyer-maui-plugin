---
id: F-007
name: Stop / Resume SDK
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Lets the app halt all SDK network activity, for example when the user opts out, and resume later.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Any time after `Init`. `Stop(true)` stops, `Stop(false)` resumes.

---

## Call Chain
```
AppsFlyerSdk.Default.Stop(shouldStop?)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: Stop]
  → RpcBridge.InvokeAsync("stop", …)
      Android wire: stop {shouldStop}
      iOS wire:     stop {shouldStop}

AppsFlyerSdk.Default.IsStopped()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: IsStopped]
  → RpcBridge.InvokeAsync("isStopped", …)
      Android wire: isStopped
      iOS wire:     isStopped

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `Stop` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `IsStopped` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `Stop(bool shouldStop = true)`; `IsStopped()`. |
| **Output** | `IsStopped` returns `Task<bool>`: result data read by `RpcBridge.ReadBool` (`false` when absent or not a boolean). The other methods return `Task`, completed when the native response arrives. Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/FacadeCoverageTests.cs` `Boolean_facade_reads_bool_from_result_data` (`IsStopped` reader). E2E `.af-e2e/test-plan.json` phase_6 (`stop_true_logged`, `suppressed_event_no_http`, `resumed_event_http_200`).

---

## Known Limitations
- `IsStopped` returns `false` when native data is missing or not a boolean (see F-003).
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F007["F-007 · Stop / Resume SDK"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F007 -->|"depends on"| F003
    classDef sdkCore fill:#4C6EF5,color:#fff
```

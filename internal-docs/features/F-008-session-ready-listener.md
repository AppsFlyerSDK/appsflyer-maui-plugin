---
id: F-008
name: Session-Ready Listener
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003, F-004]
---

## Business Purpose
Signals that the native session is established, so apps can defer work that needs a live session.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Register before `Start` so the first session-ready callback is not missed; the replay buffer covers a late subscriber.

---

## Call Chain
```
AppsFlyerSdk.Default.RegisterSessionReadyListener()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: RegisterSessionReadyListener]
  → RpcBridge.InvokeAsync("registerSessionReadyListener", …)
      Android wire: registerSessionReadyListener
      iOS wire:     registerSessionReadyListener

AppsFlyerSdk.Default.IsSessionReady()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: IsSessionReady]
  → RpcBridge.InvokeAsync("isSessionReady", …)
      Android wire: isSessionReady
      iOS wire:     isSessionReady

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → Android: AndroidRpcTransport → AndroidRpcExecutor (serial) → AppsFlyerMauiShim.executeJson
             → AppsFlyerRpcHandler.execute    [src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java]
  → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
             [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

Related public API: event `AppsFlyerSdk.SessionReady` (`SessionReadyEventArgs`).

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `RegisterSessionReadyListener` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `IsSessionReady` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `RegisterSessionReadyListener()`; `IsSessionReady()`. |
| **Output** | `IsSessionReady` returns `Task<bool>`: result data read by `RpcBridge.ReadBool` (`false` when absent or not a boolean). The other methods return `Task`, completed when the native response arrives. Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/EventPipelineTests.cs` `Session_ready_is_raised_for_any_data`, `Each_event_type_replays_independently`; `tests/AppsFlyer.Maui.Tests/FacadeCoverageTests.cs` `Boolean_facade_reads_bool_from_result_data`.

---

## Known Limitations
- There is no public unregister: `unregisterSessionReadyListener` is in the schema but listed in `NotExposed` in `tools/RpcCodegen/Program.cs`.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F008["F-008 · Session-Ready Listener"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F004["F-004 · Native-to-C# Event Routing and Replay"]:::sdkCore
    F008 -->|"depends on"| F003
    F008 -->|"depends on"| F004
    classDef sdkCore fill:#4C6EF5,color:#fff
```

---
id: F-011
name: Custom Host Configuration
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Points SDK traffic at a custom host or prefix, for example for China or other regional endpoints, and reads it back.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Before `Start`.

---

## Call Chain
```
AppsFlyerSdk.Default.SetHost(hostName, hostPrefixName?)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetHost]
  → RpcBridge.InvokeAsync("setHost", …)
      Android wire: setHost {hostName, hostPrefixName}
      iOS wire:     setHost {hostName, hostPrefixName}

AppsFlyerSdk.Default.GetHostName()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: GetHostName]
  → RpcBridge.InvokeAsync("getHostName", …)
      Android wire: getHostName
      iOS wire:     getHostName

AppsFlyerSdk.Default.GetHostPrefix()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: GetHostPrefix]
  → RpcBridge.InvokeAsync("getHostPrefix", …)
      Android wire: getHostPrefix
      iOS wire:     getHostPrefix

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetHost` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `GetHostName` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `GetHostPrefix` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `SetHost(string hostName, string? hostPrefixName = null)`; `GetHostName()`; `GetHostPrefix()`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `GetHostName` returns `Task<string?>`: result data read by `RpcBridge.ReadString` (`null` when absent). `GetHostPrefix` returns `Task<string?>`: result data read by `RpcBridge.ReadString` (`null` when absent). The other methods return `Task`, completed when the native response arrives. Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcCodegenTests.cs` `NullGuard_OnlyForRequiredNonNullableReferenceParameters` (null guard on `hostName`). No behavior test.

---

## Known Limitations
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F011["F-011 · Custom Host Configuration"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F011 -->|"depends on"| F003
    classDef sdkCore fill:#4C6EF5,color:#fff
```

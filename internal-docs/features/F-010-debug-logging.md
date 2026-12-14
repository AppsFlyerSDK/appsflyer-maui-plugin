---
id: F-010
name: Debug Logging and Log Level
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Turns on native SDK debug logs (and, on Android, sets the log level) so integrators can verify requests during development.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Before `Init` or right after it, for logs from the start of the session.

---

## Call Chain
```
AppsFlyerSdk.Default.SetDebug(enabled)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetDebug]
  → RpcBridge.InvokeAsync("enableDebug", …)
      Android wire: isDebug {isDebug←enabled}
      iOS wire:     isDebug {isDebug←enabled}

AppsFlyerSdk.Default.Android.SetLogLevel(logLevel)
    [src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs: SetLogLevel]
  → RpcBridge.InvokeAsync("setLogLevel", …)
      Android wire: setLogLevel {logLevel (transform androidLogLevel)}
      iOS: no wire name → PlatformNotSupportedException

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetDebug` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | `SetLogLevel` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `SetDebug(bool enabled)`; `SetLogLevel(string logLevel)`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcResolverTests.cs` `EnableDebug_remaps_enabled_to_isDebug`, `SetLogLevel_android_applies_androidLogLevel_transform`; `tests/AppsFlyer.Maui.Tests/RpcCodegenTests.cs` `OverrideTablesAreApplied` (C# name `SetDebug`).

---

## Known Limitations
- The C# name is `SetDebug` and the schema name `enableDebug`, but the wire method is `isDebug {isDebug}`. `docs/MAUI_API.md` says it "maps to RPC `enableDebug`", which is the schema name, not the wire name.
- `SetLogLevel` is Android-only and takes a free-form string uppercased by the `androidLogLevel` transform; invalid values are passed to native unchecked.
- The plugin's own RPC logs go to `ILogger<AppsFlyerSdk>` only when `UseAppsFlyer()` registered the `LoggerInitializer` (F-006).
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F010["F-010 · Debug Logging and Log Level"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F010 -->|"depends on"| F003
    classDef sdkCore fill:#4C6EF5,color:#fff
```

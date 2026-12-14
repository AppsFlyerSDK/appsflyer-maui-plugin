---
id: F-005
name: Plugin Metadata Reporting (setPluginInfo)
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Tells the native SDK which plugin and version sent the traffic, so AppsFlyer can attribute SDK usage and support issues to the MAUI plugin version.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Inside `Init`, immediately before the native `init` call. Internal; not callable by apps.

---

## Call Chain
```
AppsFlyerSdk.Default.SetPluginInfo(plugin, pluginVersion, additionalParams?)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetPluginInfo]
  → RpcBridge.InvokeAsync("setPluginInfo", …)
      Android wire: setPluginInfo {plugin, pluginVersion}
      iOS wire:     setPluginInfo {additionalParams, plugin, pluginVersion}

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetPluginInfo` (internal, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `plugin` (hard-coded `"xamarin"`), `pluginVersion` from `AssemblyInformationalVersionAttribute` with any `+metadata` suffix removed (falls back to the assembly version, then `0.0.0`), optional `additionalParams` (unused). |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/FacadePayloadTests.cs` `Init_sends_setPluginInfo_then_platform_init`; `tests/AppsFlyer.Maui.Tests/InitAsyncTests.cs` `Init_through_AndroidRpcExecutor_sends_setPluginInfo_then_init`.

---

## Known Limitations
- The plugin name sent is `xamarin`, not `maui`. `docs/UPDATING.md` treats this as intentional, but dashboards cannot distinguish MAUI from legacy Xamarin traffic by plugin name alone.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F005["F-005 · Plugin Metadata Reporting (setPluginInfo)"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F005 -->|"depends on"| F003
    classDef sdkCore fill:#4C6EF5,color:#fff
```

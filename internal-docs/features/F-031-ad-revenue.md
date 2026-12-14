---
id: F-031
name: Ad Revenue
type: measurement
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Reports impression-level ad revenue with the mediation and monetization network, for ROAS measurement.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
After `Start`, on each paid impression.

---

## Call Chain
```
AppsFlyerSdk.Default.LogAdRevenue(monetizationNetwork, mediationNetwork, currencyIso4217Code, revenue, additionalParameters?)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: LogAdRevenue]
  → RpcBridge.InvokeAsync("logAdRevenue", …)
      Android wire: logAdRevenue {additionalParameters, currencyIso4217Code, mediationNetwork (transform androidMediationNetwork) (valueMap), monetizationNetwork, revenue}
      iOS wire:     logAdRevenue {additionalParameters, currencyIso4217Code, mediationNetwork (transform iosMediationNetwork) (valueMap), monetizationNetwork, revenue}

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `LogAdRevenue` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `LogAdRevenue(string monetizationNetwork, string mediationNetwork, string currencyIso4217Code, double revenue, IReadOnlyDictionary<string, string>? additionalParameters = null)`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcResolverTests.cs` `LogAdRevenue_android_applies_mediationNetwork_valueMap`, `LogAdRevenue_ios_maps_mediationNetwork`, `IosMediationNetwork_transform`; `tests/AppsFlyer.Maui.Tests/RpcCodegenTests.cs` null-guard tests. Sample use in `samples/AppsFlyerTestApp/TestAppRunner.cs`.

---

## Known Limitations
- `mediationNetwork` is a free string mapped by a per-platform `valueMap` (for example `customMediation` → `custom_mediation` on Android, `custom` on iOS). Values not in the map pass through unchanged. The Android `androidMediationNetwork` transform has no C# branch in `RpcResolver.ApplyValueMapOrTransform`, so unmapped Android values are not normalized.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F031["F-031 · Ad Revenue"]:::measurement
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F031 -->|"depends on"| F003
    classDef measurement fill:#E8590C,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

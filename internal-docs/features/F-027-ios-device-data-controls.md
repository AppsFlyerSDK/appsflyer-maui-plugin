---
id: F-027
name: iOS Device Data Controls (IDFV, Device Name)
type: privacyAndIdentity
platform: ios
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Controls whether the native iOS SDK collects the IDFV and the device name.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Before `Start`.

---

## Call Chain
```
AppsFlyerSdk.Default.iOS.SetDisableIDFVCollection(disable)
    [src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs: SetDisableIDFVCollection]
  → RpcBridge.InvokeAsync("setDisableIDFVCollection", …)
      Android: no wire name → PlatformNotSupportedException
      iOS wire:     setDisableIDFVCollection {disable}

AppsFlyerSdk.Default.iOS.SetShouldCollectDeviceName(collect)
    [src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs: SetShouldCollectDeviceName]
  → RpcBridge.InvokeAsync("setShouldCollectDeviceName", …)
      Android: no wire name → PlatformNotSupportedException
      iOS wire:     setShouldCollectDeviceName {collect}

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
             [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | `SetDisableIDFVCollection` (public, generated) |
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | `SetShouldCollectDeviceName` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `SetDisableIDFVCollection(bool disable)`; `SetShouldCollectDeviceName(bool collect)`. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
No method-specific unit test. The shared request path is covered by `tests/AppsFlyer.Maui.Tests/RpcBridgeTests.cs` (envelope parsing, error mapping, timeout, cancellation) and the generated facade by `tests/AppsFlyer.Maui.Tests/RpcCodegenTests.cs` (`OutputMatchesCommittedGeneratedFilesByteForByte`). Native behavior is not tested.

---

## Known Limitations
- iOS-only: the facade lives on `AppsFlyerSdk.Default.iOS`; calling it on Android throws `PlatformNotSupportedException` without sending anything.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F027["F-027 · iOS Device Data Controls (IDFV, Device Name)"]:::privacyAndIdentity
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F027 -->|"depends on"| F003
    classDef privacyAndIdentity fill:#12B886,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

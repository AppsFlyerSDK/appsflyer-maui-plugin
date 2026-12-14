---
id: F-024
name: Android Device Identifiers (Android ID, IMEI, OAID)
type: privacyAndIdentity
platform: android
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Lets Android apps opt in to Android ID collection or pass Android ID, IMEI and OAID values they collected themselves, mainly for markets without Google Play services.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Before `Start`.

---

## Call Chain
```
AppsFlyerSdk.Default.Android.SetCollectAndroidID(isCollect)
    [src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs: SetCollectAndroidID]
  → RpcBridge.InvokeAsync("setCollectAndroidID", …)
      Android wire: setCollectAndroidID {isCollect}
      iOS: no wire name → PlatformNotSupportedException

AppsFlyerSdk.Default.Android.SetAndroidIdData(androidId)
    [src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs: SetAndroidIdData]
  → RpcBridge.InvokeAsync("setAndroidIdData", …)
      Android wire: setAndroidIdData {androidId}
      iOS: no wire name → PlatformNotSupportedException

AppsFlyerSdk.Default.Android.SetImeiData(imei)
    [src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs: SetImeiData]
  → RpcBridge.InvokeAsync("setImeiData", …)
      Android wire: setImeiData {imei}
      iOS: no wire name → PlatformNotSupportedException

AppsFlyerSdk.Default.Android.SetOaidData(oaid)
    [src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs: SetOaidData]
  → RpcBridge.InvokeAsync("setOaidData", …)
      Android wire: setOaidData {oaid}
      iOS: no wire name → PlatformNotSupportedException

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → Android: AndroidRpcTransport → AndroidRpcExecutor (serial) → AppsFlyerMauiShim.executeJson
             → AppsFlyerRpcHandler.execute    [src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | `SetCollectAndroidID` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | `SetAndroidIdData` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | `SetImeiData` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | `SetOaidData` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `SetCollectAndroidID(bool isCollect)`; `SetAndroidIdData(string androidId)`; `SetImeiData(string imei)`; `SetOaidData(string oaid)`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
No method-specific unit test. The shared request path is covered by `tests/AppsFlyer.Maui.Tests/RpcBridgeTests.cs` (envelope parsing, error mapping, timeout, cancellation) and the generated facade by `tests/AppsFlyer.Maui.Tests/RpcCodegenTests.cs` (`OutputMatchesCommittedGeneratedFilesByteForByte`). Native behavior is not tested.

---

## Known Limitations
- Android-only: the facade lives on `AppsFlyerSdk.Default.Android`; calling it on iOS throws `PlatformNotSupportedException` without sending anything.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F024["F-024 · Android Device Identifiers (Android ID, IMEI, OAID)"]:::privacyAndIdentity
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F024 -->|"depends on"| F003
    classDef privacyAndIdentity fill:#12B886,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

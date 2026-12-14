---
id: F-022
name: User PII (Email, Phone, Name, Facebook Login)
type: privacyAndIdentity
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Sends user identifiers that native hashes for partner audience matching, and clears them on logout.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
After login (set) and on logout (`ClearUserPii`).

---

## Call Chain
```
AppsFlyerSdk.Default.SetUserEmail(email)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetUserEmail]
  → RpcBridge.InvokeAsync("setUserEmail", …)
      Android wire: setUserEmail {email}
      iOS wire:     setUserEmail {email}

AppsFlyerSdk.Default.SetUserPhone(countryCode, phoneNumber)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetUserPhone]
  → RpcBridge.InvokeAsync("setUserPhone", …)
      Android wire: setUserPhone {countryCode, phoneNumber}
      iOS wire:     setUserPhone {countryCode, phoneNumber}

AppsFlyerSdk.Default.SetUserFirstName(firstName)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetUserFirstName]
  → RpcBridge.InvokeAsync("setUserFirstName", …)
      Android wire: setUserFirstName {firstName}
      iOS wire:     setUserFirstName {firstName}

AppsFlyerSdk.Default.SetUserLastName(lastName)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetUserLastName]
  → RpcBridge.InvokeAsync("setUserLastName", …)
      Android wire: setUserLastName {lastName}
      iOS wire:     setUserLastName {lastName}

AppsFlyerSdk.Default.SetUserFbLoginId(fbLoginId)
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: SetUserFbLoginId]
  → RpcBridge.InvokeAsync("setUserFbLoginId", …)
      Android wire: setUserFbLoginId {fbLoginId}
      iOS wire:     setUserFbLoginId {fbLoginId}

AppsFlyerSdk.Default.ClearUserPii()
    [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs: ClearUserPii]
  → RpcBridge.InvokeAsync("clearUserPii", …)
      Android wire: clearUserPii
      iOS wire:     clearUserPii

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
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetUserEmail` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetUserPhone` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetUserFirstName` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetUserLastName` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `SetUserFbLoginId` (public, generated) |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | `ClearUserPii` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `SetUserEmail(string email)`; `SetUserPhone(string countryCode, string phoneNumber)`; `SetUserFirstName(string firstName)`; `SetUserLastName(string lastName)`; `SetUserFbLoginId(string fbLoginId)`; `ClearUserPii()`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcBridgeTests.cs` `InvokeAsync_with_empty_mappings_drops_unmapped_parameters` (uses `clearUserPii`). No per-method tests.

---

## Known Limitations
- Values are sent in clear text to native; hashing happens in native code, which is not in this repository. The plugin never logs parameter values.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F022["F-022 · User PII (Email, Phone, Name, Facebook Login)"]:::privacyAndIdentity
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F022 -->|"depends on"| F003
    classDef privacyAndIdentity fill:#12B886,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

---
id: F-035
name: Uninstall Measurement
type: measurement
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Registers the FCM (Android) or APNs (iOS) token so AppsFlyer can detect uninstalls with silent pushes.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
After `Init`, whenever the push token is issued or refreshed. `iOS.SetUseUninstallSandbox(true)` before that for development APNs.

---

## Call Chain
```
AppsFlyerSdk.Default.UpdateUninstallToken(token)
    [src/AppsFlyer.Maui/AppsFlyerSdk.cs: UpdateUninstallToken]
  → RpcBridge.InvokeAsync("updateServerUninstallToken", …)
      Android wire: updateServerUninstallToken {token}
      iOS wire:     registerUninstall {deviceToken←token}

AppsFlyerSdk.Default.iOS.SetUseUninstallSandbox(sandbox)
    [src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs: SetUseUninstallSandbox]
  → RpcBridge.InvokeAsync("setUseUninstallSandbox", …)
      Android: no wire name → PlatformNotSupportedException
      iOS wire:     setUseUninstallSandbox {sandbox}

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
| `src/AppsFlyer.Maui/AppsFlyerSdk.cs` | `UpdateUninstallToken` (public, hand-written) |
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | `SetUseUninstallSandbox` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `UpdateUninstallToken(string token)`; `SetUseUninstallSandbox(bool sandbox)`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/FacadePayloadTests.cs` `UpdateUninstallToken_uses_platform_wire`.

---

## Known Limitations
- The C# name `UpdateUninstallToken` differs from the schema name `updateServerUninstallToken`, and iOS uses a different wire method (`registerUninstall {deviceToken}`). On iOS the token is a string; the caller must hex-encode the APNs `NSData` token.
- Getting the push token (Firebase / APNs) is the app's job; Firebase coexistence with the plugin's Android dependencies is not validated (`docs/UPDATING.md`).
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F035["F-035 · Uninstall Measurement"]:::measurement
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F035 -->|"depends on"| F003
    classDef measurement fill:#E8590C,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

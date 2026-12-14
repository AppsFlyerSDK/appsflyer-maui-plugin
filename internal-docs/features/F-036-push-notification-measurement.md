---
id: F-036
name: Push Notification Measurement
type: measurement
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Measures re-engagement from push notifications by passing the push payload to native.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
When the app receives or opens a push notification.

---

## Call Chain
```
AppsFlyerSdk.Default.Android.SendPushNotificationData(campaign, pid, isRetargeting?, additionalParameters?)
    [src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs: SendPushNotificationData]
  → RpcBridge.InvokeAsync("sendPushNotificationData", …)
      Android wire: sendPushNotificationData {additionalParameters, campaign, isRetargeting, pid}
      iOS: no wire name → PlatformNotSupportedException

AppsFlyerSdk.Default.iOS.HandlePushNotification(pushPayload)
    [src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs: HandlePushNotification]
  → RpcBridge.InvokeAsync("handlePushNotification", …)
      Android: no wire name → PlatformNotSupportedException
      iOS wire:     handlePushNotification {pushPayload}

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
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | `SendPushNotificationData` (public, generated) |
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | `HandlePushNotification` (public, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `SendPushNotificationData(string campaign, string pid, bool? isRetargeting = null, IReadOnlyDictionary<string, string>? additionalParameters = null)`; `HandlePushNotification(IReadOnlyDictionary<string, JsonElement> pushPayload)`. Required non-nullable reference parameters throw `ArgumentNullException` before anything is sent. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcCodegenTests.cs` null-guard tests (`handlePushNotification`). No behavior test.

---

## Known Limitations
- The two platforms have different APIs and payload shapes: Android takes explicit `campaign` / `pid` / `isRetargeting` / extra parameters, iOS takes the raw push payload as `IReadOnlyDictionary<string, JsonElement>`.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F036["F-036 · Push Notification Measurement"]:::measurement
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F036 -->|"depends on"| F003
    classDef measurement fill:#E8590C,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

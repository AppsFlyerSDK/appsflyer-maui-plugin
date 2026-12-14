---
id: F-014
name: Android Launcher Activity Data Collection
type: sdkCore
platform: android
status: active
last_verified: 2026-12-14
depends_on: [F-001, F-006]
---

## Business Purpose
Passes the launcher activity's intent to native so Android deep links and launch referrers that arrive on the launch intent are attributed. Without it, App Links that open the app are missed.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Automatically from `UseAppsFlyer()`: `OnCreate` of the launcher activity on cold start, and `OnNewIntent` of any activity. Runs only after the first successful `Init` (F-006). Internal; not callable by apps.

---

## Call Chain
```
AppsFlyerSdk.Default.Android.CollectDataFromLauncherActivity()
    [src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs: CollectDataFromLauncherActivity]
  → RpcBridge.InvokeAsync("collectDataFromLauncherActivity", …)
      Android wire: collectDataFromLauncherActivity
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
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | `CollectDataFromLauncherActivity` (internal, generated) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `CollectDataFromLauncherActivity()`. |
| **Output** | `Task` that completes when the native response envelope arrives (every call is request / response; there is no fire-and-forget path). Faults with `AppsFlyerException` (F-015), `TimeoutException` after 60 s, `OperationCanceledException` on caller cancellation (native work may still run in both cases), and `PlatformNotSupportedException` on a platform without the wire method. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/InitAsyncTests.cs` `Lifecycle_rpcs_before_Init_run_in_order_after_Init_and_later_ones_run_at_once`, `Failed_Init_leaves_pending_lifecycle_rpc_waiting_and_a_retry_releases_it`. E2E phase_2 / phase_3 Android deep links.

---

## Known Limitations
- The shim's context provider returns `Platform.CurrentActivity ?? Application.Context`; if the activity is gone by the time the queued call runs, native sees the application context and may not find the intent.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F014["F-014 · Android Launcher Activity Data Collection"]:::sdkCore
    F001["F-001 · SDK Initialization"]:::sdkCore
    F006["F-006 · MAUI Host Integration and Lifecycle Queue (UseAppsFlyer)"]:::sdkCore
    F014 -->|"depends on"| F001
    F014 -->|"depends on"| F006
    classDef sdkCore fill:#4C6EF5,color:#fff
```

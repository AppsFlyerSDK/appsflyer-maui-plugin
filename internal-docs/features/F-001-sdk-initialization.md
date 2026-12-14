---
id: F-001
name: SDK Initialization
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003, F-005]
---

## Business Purpose
Configures the native SDK with the app dev key (and the App Store app ID on iOS). Nothing else in the plugin reaches native in a useful state until this succeeds, and the lifecycle data queued by `UseAppsFlyer()` (launch intents, URLs, user activities) is held back until the first successful `Init`.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Once per process, before `Start()`. Typically from app startup code after `UseAppsFlyer()` has been registered in `MauiProgram`. Listener registration (`RegisterConversionListener`, `RegisterDeepLinkListener`, `RegisterSessionReadyListener`) and pre-start setters such as `SetCustomerUserId` or `DisableAutomaticDeferredDeepLink` can run before or after it; `Init` does not register listeners itself.

---

## Call Chain
```
AppsFlyerSdk.Default.Init(devKey, appId?, ct)                 [src/AppsFlyer.Maui/AppsFlyerSdk.cs: Init]
  → lock(_initGate): reuse the in-flight / completed _initTask, or start InitCoreAsync
      (same devKey/appId → same Task; different → InvalidOperationException; faulted/cancelled → retry)
  → InitCoreAsync                                                [src/AppsFlyer.Maui/AppsFlyerSdk.cs: InitCoreAsync]
      iOS without appId → InvalidOperationException ("appId is required on iOS.")
    → SetPluginInfo("xamarin", ResolvePluginVersion())           (F-005)
    → RpcBridge.InvokeAsync("init", {devKey, appId (iOS only)})  [src/AppsFlyer.Maui/Rpc/RpcBridge.cs: InvokeAsync]
        Android wire: init {devKey}
        iOS wire:     initialize {devKey, appId}
      → transport (F-003)
    → _initialized.TrySetResult()  → releases RunAfterInit lifecycle RPCs (F-006)

Init(...).WaitAsync(ct): the caller's token cancels only the caller's wait, not the shared init work.
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/AppsFlyerSdk.cs` | `Init` (public, hand-written) |
| `src/AppsFlyer.Maui/AppsFlyerSdk.cs` | `Init`, `InitCoreAsync`, `ResolvePluginVersion`, `Default`, `Android`, `iOS` accessors |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync`, `CurrentPlatform` |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | `init` wire names per platform |
| `schema/appsflyer-plugins-rpc-schema.json` | `init` method definition |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `devKey` (required, non-blank: `ArgumentException`), `appId` (required on iOS, ignored and not sent on Android), `CancellationToken`. |
| **Output** | `Task` that completes after both `setPluginInfo` and `init` native responses arrive. Faults with `AppsFlyerException` (native protocol or SDK error), `TimeoutException` (60 s per RPC), `InvalidOperationException` (iOS without `appId`, or a second call with a different key/app ID). A pre-cancelled token returns a cancelled `Task` without sending any RPC. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/InitAsyncTests.cs`: `Init_is_idempotent`, `Init_mismatched_devKey_throws`, `Init_retries_after_failure`, `Init_requires_appId_on_ios`, `Init_precancelled_token_returns_canceled_without_sending_rpcs`, `Init_caller_cancel_does_not_cancel_shared_work`, `Init_through_AndroidRpcExecutor_sends_setPluginInfo_then_init`, `Rpc_log_carries_request_id_on_success_and_failure`. `tests/AppsFlyer.Maui.Tests/FacadePayloadTests.cs`: `Init_sends_setPluginInfo_then_platform_init`, `Invalid_arguments_throw_and_send_nothing`. E2E `.af-e2e/test-plan.json` phase_1 `sdk_started` (indirectly, through `Start`).

---

## Known Limitations
- The first `Init` wins for the process: there is no API to re-initialize with a different dev key.
- Android ordering of `setPluginInfo` before `init` relies on `SemaphoreSlim` releasing waiters FIFO in `AndroidRpcExecutor` (comment in `src/AppsFlyer.Maui/Rpc/RpcTransport.cs`), which is an implementation detail of .NET, not a documented guarantee. `docs/MAUI_API.md` describes this as "one Android RPC gate"; it is two separately gated calls.
- If `Init` is never called, the lifecycle RPCs queued by `UseAppsFlyer()` wait forever (by design; see F-006).
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F001["F-001 · SDK Initialization"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F005["F-005 · Plugin Metadata Reporting (setPluginInfo)"]:::sdkCore
    F001 -->|"depends on"| F003
    F001 -->|"depends on"| F005
    classDef sdkCore fill:#4C6EF5,color:#fff
```

---
id: F-006
name: MAUI Host Integration and Lifecycle Queue (UseAppsFlyer)
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-001]
---

## Business Purpose
One builder call wires the SDK into a MAUI app: DI registration, `ILogger` hookup, and platform lifecycle hooks that forward launch intents, URLs and user activities to native. The queue ensures native never receives launch or deep-link data before `init`, which native would drop.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
`builder.UseAppsFlyer()` in `MauiProgram.CreateMauiApp`, once. The hooks then fire on platform lifecycle events for the life of the process.

---

## Call Chain
```
MauiAppBuilder.UseAppsFlyer()                                     [src/AppsFlyer.Maui/MauiAppBuilderExtensions.cs: UseAppsFlyer]
  → Services.AddSingleton(AppsFlyerSdk.Default)
  → Services.AddSingleton<IMauiInitializeService>(LoggerInitializer)  → RpcBridge.Logger = ILogger<AppsFlyerSdk>
  → ConfigureLifecycleEvents
      Android: OnCreate (savedInstanceState == null && IsLauncherActivity) / OnNewIntent (activity.Intent = intent)
               → SafeLifecycle(() => sdk.Android.CollectDataFromLauncherActivity())          (F-014)
      iOS:     FinishedLaunching → HandleLaunchOptions(options)
               OpenUrl / SceneWillConnect.UrlContexts / SceneOpenUrl → HandleOpenUrl(url, options)
               ContinueUserActivity / SceneWillConnect.UserActivities / SceneContinueUserActivity
                 → ContinueUserActivity(webpageURL, activityType)                            (F-049)
  → SafeLifecycle(sdk, action)                                      [src/AppsFlyer.Maui/MauiAppBuilderExtensions.cs: SafeLifecycle]
    → AppsFlyerSdk.RunAfterInit(action)                             [src/AppsFlyer.Maui/AppsFlyerSdk.cs: RunAfterInit]
        chains after _initialized and the previous action; tail never faults
    → exceptions → Logger.LogError("AppsFlyer lifecycle RPC failed")
```

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/MauiAppBuilderExtensions.cs` | `UseAppsFlyer`, `SafeLifecycle`, `IsLauncherActivity`, NSDictionary conversion helpers, `LoggerInitializer` |
| `src/AppsFlyer.Maui/AppsFlyerSdk.cs` | `RunAfterInit`, `_initialized` |

---

## Input / Output
| | |
|--|--|
| **Input** | `MauiAppBuilder`; platform lifecycle callbacks. |
| **Output** | Returns the builder. Lifecycle forwarding is fire-and-forget from the hook's point of view; the iOS URL / activity hooks return `false` so other handlers still run. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/InitAsyncTests.cs`: `Lifecycle_rpcs_before_Init_run_in_order_after_Init_and_later_ones_run_at_once`, `Failed_Init_leaves_pending_lifecycle_rpc_waiting_and_a_retry_releases_it`, `Throwing_lifecycle_action_faults_its_caller_and_later_actions_still_run`, `Lifecycle_rpc_does_not_run_caller_code_under_the_init_gate`. The lifecycle hooks themselves are not unit tested (they need a MAUI host); E2E phase_2 / phase_3 deep links exercise them.

---

## Known Limitations
- Apps that do not call `UseAppsFlyer()` get no launch-intent collection or iOS URL forwarding and no `ILogger` output.
- Without a successful `Init` the queued actions never run, and nothing reports that they are waiting.
- Android process-restore (non-null `savedInstanceState`) skips collection by design; a launcher `<activity-alias>` is matched by the alias name.

---

## Dependencies
```mermaid
flowchart LR
    F006["F-006 · MAUI Host Integration and Lifecycle Queue (UseAppsFlyer)"]:::sdkCore
    F001["F-001 · SDK Initialization"]:::sdkCore
    F006 -->|"depends on"| F001
    classDef sdkCore fill:#4C6EF5,color:#fff
```

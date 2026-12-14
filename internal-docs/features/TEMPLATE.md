---
id: F-NNN
name: Feature Name
type: [category]
platform: [platform]
status: active / planned / deprecated / removed
last_verified: YYYY-MM-DD
depends_on: []
---

Metadata rules:

- `type` is one of: `sdkCore`, `privacyAndIdentity`, `measurement`, `purchaseValidation`, `deepLinking`, `buildAndPackaging`.
- `active` means the current C# / shim / binding implementation supports the feature. Use `removed` for a tombstone that documents a deleted API and its replacement. Use `planned` or `deprecated` only when implementation or release evidence supports that state.
- `platform` is exactly `android`, `ios` or `both`. Use `both` when the facade has a wire method on both platforms (it lives on `AppsFlyerSdk`). Platform-only facades live on `AppsFlyerSdk.Default.Android` / `.iOS` and throw `PlatformNotSupportedException` elsewhere; say so in Known Limitations. `net10.0`, Windows and Mac Catalyst have no transport and are not a platform value.
- `depends_on` lists only feature IDs required by the implemented capability or its complete documented workflow. Do not add thematic similarity, optional configuration, helper reuse or an inverse "is used by" relationship. In dependency diagrams, `A --> B` means A depends on B.
- Update `last_verified` only after checking the current C# API (`src/AppsFlyer.Maui`, including `Generated/`), the Android shim (`native/android/shim`), the binding projects (`src/AppsFlyer.Maui.Bindings.*`), the RPC schema (`schema/appsflyer-plugins-rpc-schema.json`), the code generator (`tools/RpcCodegen`), the tests and the native pins. A prose-only edit is not implementation verification.

## Business Purpose
Why this feature exists. What the user or product loses if it is removed.

---

## Trigger
When this feature runs. State verified ordering such as before `Init`, after `Init`, before `Start`, from a `UseAppsFlyer()` lifecycle hook, once per foreground or once per process. If ordering differs by platform, list each platform separately.

---

## Call Chain
```
AppsFlyerSdk.Default[.Android|.iOS].Method(args)      [src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs or AppsFlyerSdk.cs]
  → RpcBridge.InvokeAsync("schemaName", …)            [src/AppsFlyer.Maui/Rpc/RpcBridge.cs]
      Android wire: wireName {params}
      iOS wire:     wireName {params}
  → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    → Android: AndroidRpcTransport → AndroidRpcExecutor → AppsFlyerMauiShim.executeJson → AppsFlyerRpcHandler.execute
    → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
```

Take wire names and parameter mappings from `src/AppsFlyer.Maui/Generated/RpcMap.g.cs`. The chain ends at the closed-source native RPC layers; say so.

---

## Files
| File | Role |
|------|------|

---

## Input / Output
| | |
|--|--|
| **Input** | What comes in |
| **Output** | What goes out |

Every facade returns a `Task` that completes when the native response envelope arrives; there is no fire-and-forget path. Name the result reader (`ReadString` → `null` when absent, `ReadBool` → `false` when absent or not a boolean, raw `JsonElement`). Keep `AppsFlyerException` (`Protocol` vs `Sdk`), `TimeoutException` (60 s; native work may continue), `OperationCanceledException`, `PlatformNotSupportedException`, argument exceptions and event payloads distinct. For events, say that handlers run on the native callback thread and that the last missed payload replays once to the first subscriber.

---

## Tests
`tests/AppsFlyer.Maui.Tests/<File>.cs` — test names and what they cover.

State missing native, lifecycle, packaging or end-to-end coverage explicitly. A C# test against `FakeRpcTransport` does not prove native SDK behavior; name the `.af-e2e/test-plan.json` checks when they exist.

---

## Known Limitations
- Limitation — why it exists, what the risk is

---

## Dependencies
```mermaid
flowchart LR
    FXXX["F-XXX · This Feature"]:::typeA -->|"relationship"| FYYY["F-YYY · Other Feature"]:::typeB
    [classDef blocks — one per category used]
```

Category colors: `sdkCore` #4C6EF5, `privacyAndIdentity` #12B886, `measurement` #E8590C, `purchaseValidation` #F59F00, `deepLinking` #E64980, `buildAndPackaging` #7048E8.

If `depends_on` is empty, use a standalone node and one line of prose saying why.

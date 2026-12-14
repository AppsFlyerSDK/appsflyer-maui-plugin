---
id: F-062
name: RPC Schema and Facade Code Generation
type: buildAndPackaging
platform: both
status: active
last_verified: 2026-12-14
depends_on: []
---

## Business Purpose
Generates the C# facades and the wire map from the shared plugin RPC schema, so the MAUI API stays in sync with the native bridges and with the other plugins.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Developer-run: `make update-schema` pulls the schema (`tools/RpcCodegen/update-schema.sh`) and runs `dotnet run --project tools/RpcCodegen`. The test suite fails when committed output differs from a fresh run.

---

## Call Chain
```
schema/appsflyer-plugins-rpc-schema.json (schemaVersion 1.3.1, 86 methods)
  → tools/RpcCodegen/Program.cs
      HandExposed     (init, generateInviteLink, setConsentData, updateServerUninstallToken, validateAndLogInAppPurchase → hand-written in AppsFlyerSdk.cs)
      NotExposed      (handleOpenURL, onPause, unregisterConversionListener, unregisterDeepLinkListener, unregisterSessionReadyListener)
      InternalFacades (collectDataFromLauncherActivity, continueUserActivity, handleLaunchOptions, handleOpenUrl, setPluginInfo)
      ParamOverrides, CsName (enableDebug → SetDebug)
  → src/AppsFlyer.Maui/Generated/RpcMap.g.cs          (every method: wire name + mappings per platform)
  → src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs (shared methods)
  → src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs  (Android-only)
  → src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs      (iOS-only)
```

---

## Files
| File | Role |
|------|------|
| `schema/appsflyer-plugins-rpc-schema.json` | Source of truth for method names, parameters, platforms and mappings |
| `tools/RpcCodegen/Program.cs` | Generator and its override tables |
| `tools/RpcCodegen/update-schema.sh` | Pulls a new schema |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Generated wire map |
| `src/AppsFlyer.Maui/Generated/AppsFlyerSdk.Rpc.g.cs` | Generated shared facades |
| `src/AppsFlyer.Maui/Generated/AndroidApi.Rpc.g.cs` | Generated Android facades |
| `src/AppsFlyer.Maui/Generated/IosApi.Rpc.g.cs` | Generated iOS facades |
| `tests/AppsFlyer.Maui.Tests/RpcCodegenHarness.cs` | Test harness |

---

## Input / Output
| | |
|--|--|
| **Input** | Schema JSON. |
| **Output** | Four deterministic `.g.cs` files with a `schemaVersion` header. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcCodegenTests.cs` (30 test methods: schema validation, facade placement, null guards, override tables, deterministic output, `OutputMatchesCommittedGeneratedFilesByteForByte`, `WireAliasesMatchSchema`, `ExclusionListsHold`); `tests/AppsFlyer.Maui.Tests/FacadeCoverageTests.cs` `Every_hand_exposed_method_has_a_csharp_facade`.

---

## Known Limitations
- A schema change can change a public C# signature (parameter order, nullability, type) without any compiler error in this repo; review generated diffs as public API changes.
- The unregister RPCs and `onPause` exist in the schema and the wire map but have no public facade.

---

## Dependencies
```mermaid
flowchart LR
    F062["F-062 · RPC Schema and Facade Code Generation"]:::buildAndPackaging
    classDef buildAndPackaging fill:#7048E8,color:#fff
```

No runtime feature dependency: this is build-time tooling or the base layer that other features depend on.

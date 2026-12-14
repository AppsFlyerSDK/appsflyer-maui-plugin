---
id: F-066
name: Samples, Smoke and E2E Harness
type: buildAndPackaging
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-001, F-002]
---

## Business Purpose
Provides the sample apps and scripted test plans that prove the plugin works on real devices, which unit tests cannot.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
`make smoke-android|ios`, `make e2e-android|ios`, RC workflows.

---

## Call Chain
```
samples/shared/QaRunner.cs (+ AfQaLogger, E2eStatus)  ← compiled into samples/AppsFlyer.Maui.QA and samples/AppsFlyer.Maui.Smoke
samples/AppsFlyerTestApp/TestAppRunner.cs (demo shop app; Init, GetSdkVersion, events, LogAdRevenue, invites)
.af-e2e/test-plan.json   phase_1 cold launch … phase_6 stop toggle  → scripts/af-scenario-runner.sh
.af-smoke/rc-test-plan.json  SMOKE-001..003 against the published RC package
```

---

## Files
| File | Role |
|------|------|
| `samples/shared/QaRunner.cs` | Scripted QA flow used by E2E |
| `samples/AppsFlyerTestApp/TestAppRunner.cs` | Demo app runner |
| `.af-e2e/test-plan.json` | E2E phases and log checks |
| `.af-smoke/rc-test-plan.json` | RC smoke plan |
| `scripts/af-scenario-runner.sh` | Scenario runner |
| `samples/AppsFlyer.Maui.Smoke/README.md` | Smoke app notes |

---

## Input / Output
| | |
|--|--|
| **Input** | Dev key / app ID from `.env` (`.env.example`). |
| **Output** | Log-based pass / fail per check. |

---

## Tests
This feature is the test harness.

---

## Known Limitations
- E2E covers Init, Start, Stop, events, CUID, currency, additional data, listeners, manual DDL, SDK version and UID only; most setters and platform-only APIs have no device coverage.

---

## Dependencies
```mermaid
flowchart LR
    F066["F-066 · Samples, Smoke and E2E Harness"]:::buildAndPackaging
    F001["F-001 · SDK Initialization"]:::sdkCore
    F002["F-002 · SDK Start (Launch and Sessions)"]:::sdkCore
    F066 -->|"depends on"| F001
    F066 -->|"depends on"| F002
    classDef buildAndPackaging fill:#7048E8,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

---
id: F-065
name: NuGet Packaging and Release Pipeline
type: buildAndPackaging
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-063, F-064]
---

## Business Purpose
Builds and publishes the three NuGet packages (`AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS`) through RC and production workflows.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
`make pack` locally; RC via `rc-release.yml`; production via `release.yml` after `rc-promote.yml`.

---

## Call Chain
```
Directory.Build.props (Version 7.0.4-preview, shared package metadata)
make pack → dotnet pack (3 packages; only README.md and assets/nuget-icon.png are packed besides build output)
.github/workflows/rc-release.yml: validate-release → prepare-branch → prepare-ios → run-ci (reuses ci.yml)
    → run-e2e-android / run-e2e-ios → publish-rc → open-pr → create-prerelease → rc-summary
.github/workflows/rc-smoke.yml: samples/AppsFlyer.Maui.Smoke against the published RC (.af-smoke/rc-test-plan.json)
.github/workflows/rc-promote.yml: label "pass QA ready for deploy"
.github/workflows/release.yml: validate-release → publish-to-nuget (Trusted Publishing) → create-github-release
```

---

## Files
| File | Role |
|------|------|
| `Directory.Build.props` | Version and package metadata |
| `Makefile` | `build`, `pack`, `test`, `ci` |
| `.github/workflows/ci.yml` | lint (Roslynator), build, shim-test, test |
| `.github/workflows/rc-release.yml` | RC pipeline |
| `.github/workflows/rc-smoke.yml` | Post-publish smoke |
| `.github/workflows/rc-promote.yml` | Promotion |
| `.github/workflows/release.yml` | Production publish |
| `docs/RELEASE_USER_MANUAL.md` | Release runbook |
| `.cursor/skills/rc-release/SKILL.md` | Agent skill for running an RC |

---

## Input / Output
| | |
|--|--|
| **Input** | Source tree, version. |
| **Output** | NuGet packages, GitHub prerelease / release. |

---

## Tests
`make ci` (lint, build with `AFCiNet10=true`, test); `scripts/test-*.sh` in CI; RC E2E and smoke.

---

## Known Limitations
- `PackageReleaseNotes` links to `CHANGELOG.md` on `main`, so release notes in the package point at whatever `main` has, not the released tag.
- CI builds with `AFCiNet10=true` (net10.0 only); Android and iOS builds are exercised only in RC / E2E jobs.

---

## Dependencies
```mermaid
flowchart LR
    F065["F-065 · NuGet Packaging and Release Pipeline"]:::buildAndPackaging
    F063["F-063 · Android Binding and Java Shim"]:::buildAndPackaging
    F064["F-064 · iOS Binding and Static XCFrameworks"]:::buildAndPackaging
    F065 -->|"depends on"| F063
    F065 -->|"depends on"| F064
    classDef buildAndPackaging fill:#7048E8,color:#fff
```

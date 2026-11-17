# DELIVERY-135494 Phase 3 (scoped) — implementation plan

## Source
no spec — planned directly from [DELIVERY-135494](https://appsflyer.atlassian.net/browse/DELIVERY-135494) (sections: QA test app, smoke app + test plans, workflows, docs). Out of scope: QA/GA promote-to-nuget and 6.x deprecation on nuget.org.

## Approach
Mirror the Flutter RC pipeline contracts under appsflyer-mobile-plugin-tooling and the more recent Flutter/RN workflow fixes. Keep the existing `samples/AppsFlyerTestApp` and `make smoke-*` as-is; add a contract QA app (project refs), a NuGet-pinned smoke twin, `.af-e2e` / `.af-smoke` plans, pinned `af-scenario-runner.sh`, and RC workflow YAMLs. Docs cover install/init, 6.x migration, and the release operator manual. Solution/`Makefile` wiring is a short parent merge after the sample trees exist so parallel agents never share write ownership.

## Workstreams
| # | Workstream | Objective | Files owned (write) | Depends on | Real logic? | Verify |
|---|---|---|---|---|---|---|
| 1 | qa-app | Contract QA app `com.appsflyer.engagement`, scheme `afqa-maui://`, AfDemoLogger, auto pre/post-start APIs, E2E-004..006 coverage | `samples/AppsFlyer.Maui.QA/**` | none | yes | `dotnet build samples/AppsFlyer.Maui.QA/*.csproj -f net10.0-android` (and ios TFM if Xcode present); inspect `[AF_QA]` log contract |
| 2 | smoke-plans | Smoke app with PackageReference to RC; E2E-001..006 + SMOKE-001..003 plans; pin `scripts/af-scenario-runner.sh` | `samples/AppsFlyer.Maui.Smoke/**`, `.af-e2e/**`, `.af-smoke/**`, `scripts/af-scenario-runner.sh` | none | yes | Validate JSON against tooling schema if available; `bash -n scripts/af-scenario-runner.sh`; inspect plan package/bundle IDs and `dotnet build` cmds |
| 3 | workflows | `rc-release.yml`, `rc-smoke.yml`, `rc-promote.yml`, `release.yml` (secrets ENV_FILE/NUGET_API_KEY; dry_run; E2E + smoke gates) | `.github/workflows/rc-release.yml`, `.github/workflows/rc-smoke.yml`, `.github/workflows/rc-promote.yml`, `.github/workflows/release.yml` | none | no | `actionlint` if installed, else YAML parse + path/job name inspection vs Flutter reference |
| 4 | docs | README install/init/events/deeplinks; CHANGELOG; 6.x migration; RELEASE_USER_MANUAL; `.cursor/skills/rc-release/` | `README.md`, `CHANGELOG.md`, `docs/MIGRATION_6x.md`, `docs/RELEASE_USER_MANUAL.md`, `.cursor/skills/rc-release/**` | none | no | Link/path existence check; README still builds mental model for `make run-android` |

## Open items
- resolved: App ID convention -> reuse shared QA id `com.appsflyer.engagement` (Flutter/RN/Capacitor Android; Cap iOS too). Notion `com.appsflyer.qa.maui` was wrong for the shared DEV_KEY.
- resolved: Keep existing TestApp smoke (`make smoke-*`) -> additive; do not replace.
- Parent merge after agents: add QA/Smoke projects to `AppsFlyer.Maui.sln` and optional Makefile targets (shared files, not parallel-owned).

## Risks
- Workflows that assume secrets/`ENV_FILE` cannot be dry-run end-to-end without org secrets.
- Smoke PackageReference needs a published RC version string; use a placeholder `7.0.4-rc.1` that workflows template.

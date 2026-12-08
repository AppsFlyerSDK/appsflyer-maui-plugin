---
name: rc-release
description: Describes how the RC release pipeline works for the AppsFlyer MAUI plugin and maps each stage to its workflow file. Use when inspecting, triggering, or debugging the rc-release, rc-smoke, rc-promote, or release workflows; not for day-to-day development.
globs: .github/workflows/rc-release.yml,.github/workflows/rc-smoke.yml,.github/workflows/rc-promote.yml,.github/workflows/release.yml,.af-e2e/**,.af-smoke/rc-test-plan.json,scripts/af-scenario-runner.sh
---

# RC release pipeline: AppsFlyer MAUI plugin

Use this skill when:

- You're editing any of the four release workflows (`rc-release.yml`, `rc-smoke.yml`, `rc-promote.yml`, `release.yml`).
- You're debugging a red RC gate or a missing `rc-smoke/nuget.org` check-run.
- You're about to trigger an RC and want to confirm the inputs (`version`, `dry_run`, optional native pin fields).
- A PR asks why a stage ran (or didn't).

This skill is a thin pointer. The tooling repo owns the contract text.

## Sources of truth

- Contract: <https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/contracts/rc-release-contract.md>
- E2E scenarios: <https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/contracts/e2e-test-contract.md>
- Smoke scenarios: <https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/contracts/smoke-test-contract.md>
- Operator manual: [`docs/RELEASE_USER_MANUAL.md`](../../../docs/RELEASE_USER_MANUAL.md)
- Native pins: [`native/ios/VERSIONS.md`](../../../native/ios/VERSIONS.md) and [`docs/UPDATING.md`](../../../docs/UPDATING.md#where-the-versions-live)
- Machine-readable RC plan: none. This plugin keeps the mapping in the workflows, this skill, and the operator manual.

## Stage to workflow map

| Stage | Workflow file | Job or trigger |
| --- | --- | --- |
| `RC-PREP` | `.github/workflows/rc-release.yml` | `validate-release`, `prepare-branch`, `prepare-ios` (`workflow_dispatch`); optional Android Maven pins and iOS XCFramework refresh via `scripts/rc-prep-natives.sh` |
| `RC-E2E` | `.github/workflows/rc-release.yml` | Android and iOS E2E jobs, after `RC-PREP` |
| `RC-PUBLISH` | `.github/workflows/rc-release.yml` | publish job (honors `dry_run`) |
| `RC-SMOKE` | `.github/workflows/rc-smoke.yml` | `workflow_run` on RC release success, or `workflow_dispatch` |
| `RC-PROMOTE` | `.github/workflows/rc-promote.yml` | `pull_request: labeled` with `pass QA ready for deploy` |
| `RC-RELEASE` | `.github/workflows/release.yml` | `pull_request: closed` (merged) |

Job names inside the files can differ from stage IDs. Check the YAML before you quote a job name.

## Plugin facts

- Registry: nuget.org. Packages: `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS`, one shared version from `Directory.Build.props`.
- RC version format: `7.0.4-rc.1`, regex `^\d+\.\d+\.\d+-rc\.\d+$`. Placeholder only; the workflows template the real value.
- Scenario runner: `scripts/af-scenario-runner.sh`, copied from the tooling repo at commit `c99620093d4f9e8eac385936217cab422575b2ff` (the repo has no tags). The header in the script records this pin and the local ports applied on top of it.
- Plans: `.af-e2e/test-plan.json` (E2E) and `.af-smoke/rc-test-plan.json` (smoke).
- QA app: package/bundle `com.appsflyer.engagement` (shared with Flutter/RN/Capacitor QA), URL scheme `afqa-maui://`.
- Runner labels: `ubuntu-latest` (Android E2E, promote, and the lightweight validate, release, summary, and failure-notify jobs) and `macos-15` (iOS E2E, `publish-rc`, `publish-to-nuget`, and `prepare-ios` when the iOS inputs are set).

## Expected PR checks

A healthy RC PR needs this check green before promotion:

- `rc-smoke/nuget.org`, posted by `rc-smoke.yml` after the RC is live on NuGet

Android E2E and iOS E2E are jobs inside the `rc-release.yml` dispatch run, not PR checks. `publish-rc` depends on them (and `run-ci`) directly.

`RC-PROMOTE` checks `rc-smoke/nuget.org` specifically before it strips `-rc.N`. `success` is the only accepted result; `skipped` and missing fail the promote.

The `run-ci` job in `rc-release.yml` calls `.github/workflows/ci.yml` via `workflow_call` against the release branch commit (lint, build, shim tests, C# tests, and script tests). `publish-rc` requires `run-ci` and both E2E jobs to succeed before it runs.

## When smoke runs and when it doesn't

- Runs automatically after the RC release workflow succeeds with `dry_run=false`.
- Runs manually through `workflow_dispatch` on `rc-smoke.yml` with the RC version and release branch. Use it for reruns.
- Skipped when the parent RC release run was `dry_run=true`. The workflow posts a `skipped` check-run.

## Gates that fail a run on purpose

Causes and remedies are in the manual's [Release gates](../../../docs/RELEASE_USER_MANUAL.md#release-gates) section.

- `release.yml`: a non-dry-run `workflow_dispatch` must run from `main`. `allow_existing_nuget` skips the "already on nuget.org" check but compares the local build to the published packages first.
- `rc-smoke.yml`: only `CHANGELOG.md` and `README.md` may change after the RC tag, and a missing RC tag fails the run.
- `rc-promote.yml`: checks out the PR head SHA and pushes with `--force-with-lease` against it, failing if a commit landed after smoke.
- `validate-release`: setting only one of `ios_lib_version` / `ios_rpc_version` fails before the release branch is cut.
- `scripts/rc-prep-natives.sh`: iOS refresh needs `codesign` and fails closed without it, so `prepare-ios` runs on `macos-15` when the iOS inputs are set. Its push to the release branch is fast-forward only. Every later job checks out `prepare-ios`'s `head_sha`, not `prepare-branch`'s.

## Secrets consumed

Names only:

| Secret | Stage | Purpose |
| --- | --- | --- |
| `ENV_FILE` | `RC-E2E`, `RC-SMOKE` | Test-app `.env` contents (`AF_DEV_KEY`, `AF_APPLE_APP_ID`) |
| `NUGET_USER` | `RC-PUBLISH`, `RC-RELEASE` | nuget.org username for Trusted Publishing (`NuGet/login@v1` OIDC → short-lived key). No long-lived API key. |
| `CI_SLACK_HOOK` | summary / failure-notify jobs | Incoming webhook (RN name). `#mobile_releases` plugin template (`:dotnet:` fence). Dry-run posts tagged; failures always. |

Trusted Publishing policies on nuget.org must allow `.github/workflows/rc-release.yml` and `.github/workflows/release.yml` for this repo.

## Do not

- Don't add release stages that aren't in the tooling `rc-release-contract.md`.
- Don't bypass `RC-PROMOTE` by pushing a version-strip commit to the release branch.
- Don't republish the same RC version. Bump to `rc.N+1` and rerun.
- Don't edit `scripts/af-scenario-runner.sh` in place. Refresh it from the tooling repo at a new commit SHA, then update the `PINNED:` header and re-apply or drop the local ports it lists.
- Don't copy contract text into this skill. Link to the tooling repo.

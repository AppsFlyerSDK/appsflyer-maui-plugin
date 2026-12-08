# Release user manual (AppsFlyer MAUI plugin)

Operator guide for cutting and shipping a release candidate (RC) of `AppsFlyer.Maui`. Read it end to end the first time. After that you'll mostly use steps 1, 4, and 5.

The pipeline follows the shared RC contract in [`appsflyer-mobile-plugin-tooling`](https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling), the same flow the Flutter plugin uses. This manual maps the contract's stage IDs to the MAUI workflow files. For stage meaning and pass criteria, read the [RC release contract](https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/contracts/rc-release-contract.md). The Flutter equivalent of this manual is [`examples/flutter/RELEASE_USER_MANUAL.md`](https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/examples/flutter/RELEASE_USER_MANUAL.md).

You don't need a local checkout to run a release. Everything runs from the Actions tab.

Scope: this manual covers the RC pipeline through the production publish workflow. Promoting packages in the QA and GA NuGet feeds, and deprecating the 6.x packages on nuget.org, are tracked outside DELIVERY-135494.

## Version format

- RC versions look like `7.0.4-rc.1`. The regex is `^\d+\.\d+\.\d+-rc\.\d+$`. `7.0.4-rc.1` is the placeholder used in this manual and in the smoke app template; the workflows substitute the real version.
- All three packages ship at the same version: `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, and `AppsFlyer.Maui.Bindings.iOS`. The single source is `<Version>` in `Directory.Build.props`.
- NuGet doesn't allow republishing a version. A failed RC means `rc.N+1`, never a rerun of the same number.
- The current preview is `7.0.4-preview`. See the [changelog](../CHANGELOG.md).

## Prerequisites

- Write access to the plugin repo on GitHub.
- Repo secrets set. Ask an admin if one is missing.
- The native SDK versions you intend to ship. Check what the branch pins today: [iOS](../native/ios/VERSIONS.md) and [Android](UPDATING.md#where-the-versions-live). You can leave them as-is, or pass the optional workflow inputs in step 1 so `RC-PREP` bumps the Android Maven pins and refreshes the iOS XCFrameworks (see [iOS framework verification](#ios-framework-verification)).

### Secrets

Names only. Never paste values into an issue, PR, or log.

| Secret | Used by | Contents |
| --- | --- | --- |
| `ENV_FILE` | `RC-E2E`, `RC-SMOKE` | Test-app `.env` contents. Must set `AF_DEV_KEY` and `AF_APPLE_APP_ID` (same keys as `.env.example`) for an AppsFlyer app that launches cleanly on both platforms. |
| `NUGET_USER` | `RC-PUBLISH`, `RC-RELEASE` | nuget.org **username** (not email, not an API key). Used with [Trusted Publishing](https://andrewlock.net/easily-publishing-nuget-packages-from-github-actions-with-trusted-publishing/) / `NuGet/login@v1` to exchange a GitHub OIDC token for a short-lived push key. |
| `CI_SLACK_HOOK` | RC / smoke / promote / release summary and failure-notify jobs | Incoming webhook URL for `#mobile_releases`. Same secret **name** as React Native. Posts use the plugin-bot template (`:dotnet:` fence, `<!here>`, checks, install, sources). Dry runs still notify with a `:test_tube: *[DRY RUN]*` prefix; failures always notify. |

Do **not** store a long-lived `NUGET_API_KEY` in GitHub. On nuget.org, create two Trusted Publishing policies (one per push workflow):

| Policy field | RC publish | Production publish |
| --- | --- | --- |
| GitHub repository | owner/repo for this plugin | same |
| Workflow file | `.github/workflows/rc-release.yml` | `.github/workflows/release.yml` |
| Package owner | the AppsFlyer (or org) account that owns `AppsFlyer.Maui*` | same |

The first successful OIDC login activates each policy from “partially active” to active.

`RC-SMOKE` reads the same `ENV_FILE` as `RC-E2E`, so both stages test the same app configuration. The QA app reuses the shared QA package/bundle id `com.appsflyer.engagement` (same as Flutter/RN/Capacitor under the test DEV_KEY).

### Runner labels

| Stage | Platform | Runner label |
| --- | --- | --- |
| `RC-PREP`, `RC-PROMOTE` | n/a | `ubuntu-latest` (`prepare-ios` moves to `macos-15` when the iOS inputs are set) |
| `RC-PUBLISH` (`publish-rc`), `RC-RELEASE` (`publish-to-nuget`) | n/a | `macos-15` |
| `RC-E2E`, `RC-SMOKE` | Android | `ubuntu-latest` (emulator via `reactivecircus/android-emulator-runner`) |
| `RC-E2E`, `RC-SMOKE` | iOS | `macos-15` |

`RC-RELEASE` also runs its lightweight validate, GitHub release, and summary jobs on `ubuntu-latest`.

The iOS binding targets `net10.0-ios26.0`, which needs the Xcode 26 platform pack. Confirm the `macos-15` image has a matching Xcode before the first run. All jobs pick the .NET SDK from `global.json`.

### Tooling pin

The scenario runner and plan schemas come from the tooling repo, pinned to a commit so a tooling change can't break an RC mid-flight.

- Pin: `AppsFlyerSDK/appsflyer-mobile-plugin-tooling@c99620093d4f9e8eac385936217cab422575b2ff`, recorded in the `PINNED:` header of `scripts/af-scenario-runner.sh`. The tooling repo has no tags or releases.
- `scripts/af-scenario-runner.sh` is a copy of the tooling script at that commit, plus local ports. Don't edit it in place; refresh it from the tooling repo and record the new commit SHA in the [changelog](../CHANGELOG.md).
- Plans: `.af-e2e/test-plan.json` (E2E) and `.af-smoke/rc-test-plan.json` (smoke).

#### Local ports on top of the pin

The upstream script doesn't have these behaviors. A refresh from tooling drops them unless you re-apply them. The `PINNED:` header in `scripts/af-scenario-runner.sh` lists them; keep it in sync with this list.

- Android logcat peek, `</dev/null` on `run_phase_command`, anchored `payload_check`, the `count_matches` `0\n0` fix, bash 3.2 empty-array handling, `fail_action: warn`, and `ios_approve_url_scheme` (dismisses the iOS 17/18 "Open in <App>?" prompt on `simctl openurl`).
- `redact_secrets`. It replaces dev-key values (`AF_DEV_KEY`, `DEV_KEY`, `appsflyerKey`, and variants, plus literal values of 8+ characters from the environment or `.env`) with `REDACTED` in phase logs. It fails closed: if redaction can't finish, the file is replaced with a `[REDACTION FAILED]` marker and the run aborts.
- `scrub_ids`. It masks device and customer identifiers (GAID, OAID, `android_id`, IDFA, IDFV, `customer_user_id`) in check evidence before it lands in the report.
- Per-platform `pattern` objects and the `"regex": true` option on `absent` checks (see below).
- The iOS launch-time log window (`IOS_LAUNCH_START`) and PID-filtered collection (`IOS_LAST_PID`, live `ios_get_pid` refresh).
- `validate_check` rewrites. `scripts/test-validate-check.sh` extracts that function from the runner by name, so a rename or restructure breaks the test.

#### Test plan extensions

`.af-e2e/test-plan.json` uses two fields the shared tooling schema doesn't define.

- **Platform-keyed `pattern`.** `"pattern"` can be a string or an object keyed by platform, for example `{ "android": "preparing data:.*af_qa_identity_check", "ios": "[AF_QA][logEvent] name=af_qa_identity_check" }`. Give every check a key for every platform the plan runs on. A missing or misspelled platform key resolves to an empty pattern, which `validate_check` treats as a failure.
- **`absent.regex`.** `absent` checks match as literal strings by default, because patterns such as `[AF_QA][logEvent] error:` contain brackets. Set `"regex": true` to match as an extended regex (`grep -E`). `suppressed_event_no_http` uses `"regex": true` for its `.*` wildcard pattern.

On iOS, `user_id_in_payload` and `additional_data_in_payload` use unmatchable sentinel patterns and intentionally `WARN` as unverified because AppsFlyerLib 7.x doesn't log request bodies. On Android, both checks read the native `preparing data:` payload and fail on a miss via per-platform `fail_action`.

#### iOS framework verification

Set `ios_lib_version` and `ios_rpc_version` in step 1 and the `prepare-ios` job refreshes both static XCFrameworks on a `macos-15` runner, then commits them to the release branch. It runs `scripts/rc-prep-natives.sh` with `IOS_LIB` and `IOS_RPC`, which verifies the downloaded XCFrameworks before it updates [`VERSIONS.md`](../native/ios/VERSIONS.md):

- `codesign --verify --strict -R "=anchor apple generic ..."` on both XCFrameworks, then `TeamIdentifier=6UQAD4B3U2` (`AF_TEAM_ID` at the top of the script).
- `nm -gU` on every `AppsFlyerRPC` slice for the `AppsFlyerRPCBridge` class symbol that the iOS binding force-links with `-u`. If an RPC bump renames the class or module, prep fails here instead of at consumer link time.

`codesign` exists only on macOS, so `prepare-ios` runs on `macos-15` when both iOS inputs are set and on `ubuntu-latest` otherwise. The script fails closed with `codesign not available` anywhere the tool is missing. A failed verification stops the RC before E2E, and the release branch keeps the frameworks it had. You can still run the script on a Mac and commit to the base branch before dispatching; with the iOS inputs empty, `RC-PREP` ships whatever iOS frameworks the base branch holds.

The Team ID check can't cover an unsigned static zip, and the script doesn't compare zip hashes. If AppsFlyer legitimately changes its Apple team, the script fails with `Unexpected TeamIdentifier`. Confirm the new team ID with the iOS SDK owners, then update `AF_TEAM_ID`. Don't bypass the check.

## Stage map

| Stage | What it does | Workflow file | Job or trigger |
| --- | --- | --- | --- |
| `RC-PREP` | Validates inputs, cuts the release branch, applies version bumps, optional Android pin bump and iOS XCFramework refresh | `.github/workflows/rc-release.yml` | `validate-release`, `prepare-branch`, and `prepare-ios` jobs, `workflow_dispatch` |
| `RC-E2E` | Runs the E2E plan on plugin source, Android and iOS | `.github/workflows/rc-release.yml` | Android and iOS E2E jobs, run after `RC-PREP` |
| `RC-PUBLISH` | Packs and pushes the RC to NuGet (honors `dry_run`) | `.github/workflows/rc-release.yml` | publish job, needs E2E `success` |
| `RC-SMOKE` | Installs the published RC into the smoke app and runs `SMOKE-001` to `SMOKE-003` | `.github/workflows/rc-smoke.yml` | `workflow_run` after RC release, or `workflow_dispatch` |
| `RC-PROMOTE` | Verifies smoke, strips `-rc.N` | `.github/workflows/rc-promote.yml` | `pull_request: labeled` |
| `RC-RELEASE` | Publishes the production build, cuts the GitHub release | `.github/workflows/release.yml` | `pull_request: closed` (merged) |

### Release gates

These checks fail a run on purpose. Each has one remedy.

| Gate | Where | Message | Cause and remedy |
| --- | --- | --- | --- |
| Production dispatch from `main` only | `release.yml`, validate job | `Production publish must be dispatched from main` | A manual `workflow_dispatch` with `dry_run=false` ran from another ref. Re-dispatch with **Use workflow from** set to `main`, or set `dry_run=true` to test from a branch. The merge-triggered run is unaffected. |
| Post-tag integrity | `rc-smoke.yml`, before the registry poll | `Files changed after RC tag <version> was cut` | Only `CHANGELOG.md` and `README.md` may change between the RC tag and the smoke-verified commit. Any other file means the published RC isn't what's on the branch. Revert the change, or ship the fix as `rc.N+1`. Dry runs exit before this check. |
| RC tag present | `rc-smoke.yml`, same step | `RC tag <version> not found; cannot verify post-tag changes` | The tag anchors the check above, so a missing tag fails the run. Check that the tag name matches the RC version exactly. If the tag was deleted, ship `rc.N+1`. |
| Smoke-verified SHA | `rc-promote.yml`, push | Rejected push (`--force-with-lease`) | `RC-PROMOTE` checks out the PR head SHA and pushes the version-strip commit with `--force-with-lease` against that SHA, which rejects concurrent pushes that land after `head.sha` was captured. For doc-only commits (`CHANGELOG.md` or `README.md`), rerun `rc-smoke.yml` on the new tip and reapply the promote label. For code commits, `rc-smoke.yml` fails the post-tag integrity check; revert the commit or ship `rc.N+1`. |

Job names inside each file can differ from the stage IDs. The table is the mapping; the `rc-release` skill at [`.cursor/skills/rc-release/SKILL.md`](../.cursor/skills/rc-release/SKILL.md) keeps the same map for agents.

## Step 1: trigger the RC workflow

1. Open Actions, pick **RC - Release Candidate** (`rc-release.yml`).
2. Set **Use workflow from** to the base branch that should become the release tip (usually `development`). Do not dispatch from a `releases/**` branch; the workflow rejects that.
3. Fill in the workflow inputs (see `on.workflow_dispatch.inputs` in the YAML):

   | Input | Example | Notes |
   | --- | --- | --- |
   | `version` | `7.0.4-rc.1` | Must match `^\d+\.\d+\.\d+-rc\.\d+$`. |
   | `dry_run` | `true` (default) | `true`: cut branch, run E2E, pack, open PR; skip NuGet push and `create-prerelease` (no prerelease tag created). `false`: also push the three packages to nuget.org and create the prerelease tag. |
   | `android_sdk_version` | `7.0.4` | Optional. With `android_bridge_version`, bumps `native/android/shim/build.gradle.kts` and the Android binding csproj (`af-android-sdk-base` is resolved from the SDK POM on `https://art.af-sdk.io/android/maven/`). Empty = keep current. |
   | `android_bridge_version` | `7.0.13` | Optional. Required when `android_sdk_version` is set. |
   | `ios_lib_version` | `7.0.4` | Optional. AppsFlyerLib release tag on `AppsFlyerSDK/AppsFlyerFramework`. Set it together with `ios_rpc_version`. To move only the RPC, pass the current AppsFlyerLib tag from [`VERSIONS.md`](../native/ios/VERSIONS.md). |
   | `ios_rpc_version` | `7.0.41` | Optional. AppsFlyerRPC release tag on `AppsFlyerSDK/appsflyer-apple-rpc`. Set it together with `ios_lib_version`. |
4. Click **Run workflow**.

Leave the native inputs empty to ship whatever the base branch already pins. Set the Android or iOS pair when this RC should move those natives; `RC-PREP` commits the changes on the release branch via `scripts/rc-prep-natives.sh`. Setting only one input of a pair fails `validate-release` before the branch is cut.

The release branch freezes at this point (`releases/<major>.x.x/<major>.<minor>.x/<version>`, e.g. `releases/7.x.x/7.0.x/7.0.4-rc.1`). Every later job in this run checks out that branch tip. Fixes pushed to the base branch do not reach the in-flight RC. Push RC fixes to the release branch, then re-dispatch this workflow. Once the RC is on nuget.org, any change other than `CHANGELOG.md` or `README.md` fails the smoke post-tag check, so ship it as `rc.N+1`.

## Step 2: wait for the automated gates

| Check | Stage | Notes |
| --- | --- | --- |
| Android E2E | `RC-E2E` | Required before `RC-PUBLISH`. Must be `success`. |
| iOS E2E | `RC-E2E` | Required before `RC-PUBLISH`. Must be `success`. |
| `rc-smoke/nuget.org` | `RC-SMOKE` | Appears only after `RC-PUBLISH` succeeds with `dry_run=false`. |

- E2E red: fix the plugin on the release branch and push, then re-dispatch `rc-release.yml` with the same `version` (E2E does not auto-rerun on push). If that version is already on nuget.org, bump to `rc.N+1` instead.
- Publish fails on a version collision: bump to `rc.N+1` and rerun step 1.
- `rc-smoke/nuget.org` red: the RC on nuget.org is broken. Bump to `rc.N+1`.
- `rc-smoke/nuget.org` skipped: the parent run was a dry run, or the RC isn't indexed yet. See [Smoke is skipped](#smoke-is-skipped). `RC-PROMOTE` rejects `skipped`.

## Step 3: review the PR

The RC workflow opens a PR from the release branch to the default branch after publish. Check:

- Version bumps in `Directory.Build.props` and the README status line.
- Native pins in [`native/ios/VERSIONS.md`](../native/ios/VERSIONS.md) and the Android pins in [UPDATING](UPDATING.md#where-the-versions-live).
- A `CHANGELOG.md` section for the new version. Move the `Unreleased` entries under it.
- All gates green on the PR head SHA.

## Step 4: apply the promote label

When everything is green, add the label `pass QA ready for deploy` to the PR. `RC-PROMOTE`:

- Checks that `rc-smoke/nuget.org` is `success` on the PR head SHA. A missing, in-progress, or `skipped` check fails with a PR comment. Fix it and reapply the label.
- Strips `-rc.N` from every version surface and pushes to the release branch.
- Updates the PR description to say it's ready to merge.

## Step 5: merge the PR

A human merges. Org rules block bot merges. The merge needs all checks green and a PR approval; if you pushed commits to the release branch yourself, a second maintainer must approve.

`RC-RELEASE` fires on the merge. It pushes the stable packages to NuGet via Trusted Publishing (`NUGET_USER` + OIDC) and creates the GitHub release with notes from `CHANGELOG.md`. Check <https://www.nuget.org/packages/AppsFlyer.Maui> after a few minutes of indexing.

### Production recovery: `allow_existing_nuget`

`release.yml` also has a `workflow_dispatch` entry point for recovery. It takes `version` (must match `Directory.Build.props` on the selected ref), `dry_run`, and `allow_existing_nuget`. A non-dry-run dispatch must run from `main`.

If the packages reached nuget.org and only `create-github-release` failed, use **Re-run failed jobs** on the original `release.yml` run first. It reruns only the failed job, so nothing is repacked or pushed again. The same works when the publish job failed after pushing some of the packages: the rerun repacks the same commit and pushes with `--skip-duplicate`, so nuget.org keeps what's live and gets the rest. RC runs behave the same way.

By default the validate job fails if the tag already exists or any of the three packages is already on nuget.org for that version. Set `allow_existing_nuget=true` only when a rerun of the original run isn't possible and you need to finish the release.

- It turns off the "already on nuget.org" duplicate-version check for a production run, and the run logs a warning instead. The tag check is unchanged.
- Before the push, the publish job downloads each published package (`AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS`, `AppsFlyer.Maui`) and compares SHA-512 hashes of the package files, excluding nuget.org's `.signature.p7s`, against the package built in this run. A mismatch fails the run with `built in this run differs from the package published on nuget.org`. Run it from the same commit that produced the original publish. A package that isn't on nuget.org yet (404) is pushed normally.
- Any dispatcher with write access can set it, and there's no approval gate. Tell the release owner before you use it.

## Dry run

A dry run exercises the pipeline without touching NuGet.

1. Run step 1 with `dry_run=true` and a scratch version such as `99.99.99-rc.1`.
2. Confirm E2E runs, the publish job skips the NuGet push, `create-prerelease` is skipped (no prerelease tag created), the PR opens, and `rc-smoke/nuget.org` posts `skipped`.
3. Clean up. Delete the release branch and the scratch PR.

`dry_run=true` flows through the whole pipeline: no publish, smoke exits early with `skipped`, and `RC-PROMOTE` has nothing valid to promote.

To check the package contents locally without CI, run `make pack`. It writes three nupkgs to `artifacts/local-feed` and restores `AppsFlyer.Maui` into a throwaway project. See the [release checklist](UPDATING.md#release-checklist).

## Troubleshooting

### E2E is red

- Open the failing run and download the E2E report artifact for the platform.
- Find the first failed check in the JSON report and read its evidence.
- Fix the plugin on the release branch and push, then re-dispatch `rc-release.yml` (same `version` if it is not on nuget.org yet).

### Smoke is red

Diagnose before you bump.

- **The RC on nuget.org is broken** (missing native binding, bad package layout, SDK regression): bump to `rc.N+1` and rerun step 1. The old RC stays on NuGet but is superseded.
- **Only the test harness is broken** (smoke plan, runner script, smoke app, workflow YAML): fix it on the release branch and ship it as `rc.N+1`. The post-tag check fails any rerun of the same RC once files other than `CHANGELOG.md` or `README.md` changed after the tag.
- **A flake with no code change** (emulator, network, indexing): rerun `rc-smoke.yml` with the same RC version and release branch. A fresh `rc-smoke/nuget.org` check posts on the tip, and you reapply the promote label.

### Smoke is skipped

- Parent run was `dry_run=true`: rerun step 1 with `dry_run=false`.
- The RC isn't indexed on NuGet yet: wait a few minutes, then run `rc-smoke.yml` manually (`workflow_dispatch`) with the RC version and release branch.

### Production publish rejected or recovered

- `Production publish must be dispatched from main`: see [Release gates](#release-gates). Dispatch from `main`.
- `AppsFlyer.Maui <version> is already on nuget.org` or `Tag <version> already exists`: the version is spent. If the packages are live and only the GitHub release is missing, use **Re-run failed jobs** on the original run, then [`allow_existing_nuget`](#production-recovery-allow_existing_nuget) if that isn't possible. Otherwise bump the version.

### Promote fails on the SHA check

Another commit reached the release branch after smoke. Don't push a fix straight to the branch and relabel. Rerun `rc-smoke.yml` so the check posts on the new tip, then reapply the label.

### Rerun smoke only

Dispatch `rc-smoke.yml` with the exact published RC version and the release branch. Use it for flakes. A new check posts on the branch tip.

### Roll back a bad production release

Out of scope. NuGet versions are immutable. Coordinate with engineering leadership; the fix is a new patch version.

## Reference

- [RC release contract](https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/contracts/rc-release-contract.md)
- [E2E contract](https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/contracts/e2e-test-contract.md)
- [Smoke contract](https://github.com/AppsFlyerSDK/appsflyer-mobile-plugin-tooling/blob/main/contracts/smoke-test-contract.md)
- [Ship a plugin update](UPDATING.md)
- [Changelog](../CHANGELOG.md)
- [README](../README.md)

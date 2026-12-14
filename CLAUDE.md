# CLAUDE.md

Guidance for Claude Code and other agents working in the AppsFlyer .NET MAUI plugin.

## Repository overview

`AppsFlyer.Maui` is the AppsFlyer SDK 7 plugin for .NET MAUI (.NET 10; Android API 23+, iOS 15+). It is a thin C# layer that sends JSON-RPC requests to the SDK 7 native bridges:

- **Android:** a Java shim (`native/android/shim`) over `com.appsflyer:af-android-plugin-bridge`, with `af-android-sdk` pulled from Maven.
- **iOS:** the bound `AppsFlyerRPCBridge` class from the committed static `AppsFlyerRPC.xcframework`, linked with `AppsFlyerLib.xcframework`.

Most C# facades are generated from `schema/appsflyer-plugins-rpc-schema.json`. Three NuGet packages ship: `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android` and `AppsFlyer.Maui.Bindings.iOS`. The version is set in `Directory.Build.props`.

### Layout

| Path | What it is |
|------|------------|
| `src/AppsFlyer.Maui/` | Public API: `AppsFlyerSdk.cs` (hand-written `Init`, events, invite / consent / uninstall / purchase facades), `MauiAppBuilderExtensions.cs` (`UseAppsFlyer()`), `Models.cs` |
| `src/AppsFlyer.Maui/Generated/` | `RpcMap.g.cs` and `*.Rpc.g.cs` facades. Generated, do not hand-edit |
| `src/AppsFlyer.Maui/Rpc/` | `RpcBridge` (send, timeout, envelope, events), `RpcProtocol` (envelope types, mapping resolver), `RpcTransport` (Android serial executor, iOS callback task), `RpcJson` |
| `src/AppsFlyer.Maui/Platforms/` | Android and iOS transports |
| `src/AppsFlyer.Maui.Bindings.Android/` | Builds and binds the shim AAR; Maven pins for the bridge and SDK |
| `src/AppsFlyer.Maui.Bindings.iOS/` | `ApiDefinition.cs` and native references to the XCFrameworks |
| `native/android/` | Gradle project for the Java shim |
| `native/ios/frameworks/` | Committed static XCFrameworks (`native/ios/VERSIONS.md`) |
| `schema/` | Shared plugin RPC schema |
| `tools/RpcCodegen/` | Facade and wire-map generator |
| `tests/AppsFlyer.Maui.Tests/` | xUnit tests (net10.0, `FakeRpcTransport`) |
| `tests/android-shim/` | JVM tests for the shim |
| `samples/` | `AppsFlyerTestApp` demo app, `AppsFlyer.Maui.QA` / `AppsFlyer.Maui.Smoke` (built from `samples/shared`) |
| `.af-e2e/`, `.af-smoke/` | E2E and RC smoke test plans |
| `docs/` | `MAUI_API.md` (public API reference), `UPDATING.md` (maintainer guide), `RELEASE_USER_MANUAL.md`, `MIGRATION_6x.md` |

### Commands

```bash
make test                      # shim JVM tests + C# tests with coverage
make ci                        # Roslynator lint, net10.0 build, tests (what CI runs)
make build CONFIGURATION=Release
make pack                      # three NuGet packages into artifacts/local-feed
make update-schema             # pull the schema and regenerate src/AppsFlyer.Maui/Generated
make smoke-android | smoke-ios # device / simulator smoke
make e2e-android | e2e-ios     # E2E plan in .af-e2e/test-plan.json
```

### Rules

- Read `docs/UPDATING.md` before changing the plugin.
- Do not hand-edit `src/AppsFlyer.Maui/Generated/`. Change the schema or the tables in `tools/RpcCodegen/Program.cs`, regenerate, and commit the output; `RpcCodegenTests.OutputMatchesCommittedGeneratedFilesByteForByte` fails otherwise.
- Treat any change to a generated signature as a public API change. Update `docs/MAUI_API.md` and `CHANGELOG.md` with it.
- Never log RPC parameter values or event payloads.
- Native pins live in two places on Android (`native/android/shim/build.gradle.kts` and the `AndroidMavenLibrary` items in the Android binding csproj). The iOS Swift-mangled class name `_TtC12AppsFlyerRPC18AppsFlyerRPCBridge` appears in `ApiDefinition.cs`, the iOS binding linker flags and `scripts/rc-prep-natives.sh`.
- Release pipeline (`rc-release.yml`, `rc-smoke.yml`, `rc-promote.yml`, `release.yml`): see `.cursor/skills/rc-release/SKILL.md` and `docs/RELEASE_USER_MANUAL.md`.

## AI delivery workflow

The feature delivery workflow (Alice PM → Bob/Erin → Dave) is described in `.claude/WORKFLOW.md`.

### Starting a feature

To start the full feature delivery workflow, use the slash command:

```
/af-ship <short description>
```

Variants: `/af-ship-from-prd <notion-url-or-path>` and `/af-ship-from-tech-design <notion-url-or-path>`. `/af-quiz-me` builds a quiz from a tech design and the feature catalog.

This invokes Alice, who writes a PRD, coordinates Bob and Erin if needed, and
manages Dave through tech design, implementation, and feature documentation.
Nothing else triggers the full workflow — all other requests go directly to the
relevant skill.

### Direct invocation

For everything outside of feature delivery, invoke skills directly:

| Task | Invoke |
|------|--------|
| Code question, architecture, implementation | `dave-maui-engineer` |
| Maintenance task (see list below) | `dave-maui-engineer` |
| Platform API research, version behavior | `bob-maui-researcher` |
| Payload analysis, field mapping, schema review | `erin-maui-analyst` |

For RC and release pipeline questions, use the existing `.cursor/skills/rc-release/SKILL.md`.

### Feature catalog

`internal-docs/features/` holds one `F-NNN-<slug>.md` per public capability (C# API, Android shim and binding, iOS binding, code generation, packaging), with call chains verified against the code. Start from `internal-docs/features/INDEX.md` (includes a public API → feature table) and `internal-docs/features/DIAGRAM.md`; new docs follow `internal-docs/features/TEMPLATE.md`. Regenerate or extend with `.claude/prompts/generate-feature-catalog.md`. The issue-case bank (`internal-docs/issue-cases/`) has not been generated yet — `.claude/prompts/generate-issue-cases.md` builds it.

## Maintenance bypass

The following do not require a PRD or Alice review — invoke Dave directly:

- Version bumps (`Directory.Build.props` `Version`, README install snippets, sample / smoke version placeholders)
- `CHANGELOG.md` updates
- Native SDK / `af-android-plugin-bridge` / `AppsFlyerRPC` / `AppsFlyerLib` pin bumps with no public C# API change (Gradle + binding csproj on Android, XCFrameworks + `native/ios/VERSIONS.md` on iOS)
- Regenerating `src/AppsFlyer.Maui/Generated/` when no public signature changes
- CI workflow and script fixes under `.github/workflows/` and `scripts/`
- `samples/`, `.af-e2e/` and `.af-smoke/` changes
- Doc-only edits in `docs/`, `README.md` or `internal-docs/`
- Lint/formatting fixes, renames, dead-code removal, comment cleanup with no public API change

## Output contract

Every `/af-ship` deliverable must include:

- Alice PRD (`internal-docs/prds/`)
- Bob findings (if invoked, `internal-docs/researches/`)
- Erin payload impact (if invoked, `internal-docs/payloads/`)
- Dave tech design (`internal-docs/tech-designs/`)
- Dave implementation + unit tests
- Dave feature doc (`internal-docs/features/`)
- Alice sign-off at each phase

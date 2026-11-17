# AppsFlyer.Maui.Smoke

Post-publish RC smoke app for DELIVERY-135494. It behaves like the QA app contract and consumes `AppsFlyer.Maui` from a NuGet feed, so the plan runs against the published artifact instead of plugin source.

| | |
| :--- | :--- |
| App id | `com.appsflyer.engagement` (Android and iOS) |
| URL scheme | `afqa-maui://` |
| Log contract | `[AF_QA]...` lines on stdout, logcat tag `AF_QA`, and `af_qa_logs.txt` in the app data dir |
| Auto-run | Starts on first page appearance; no taps needed |
| Plan | `.af-smoke/rc-test-plan.json` (SMOKE-001..003) |

<!--
  The AppsFlyer.Maui version is a PLACEHOLDER (7.0.4-rc.1) in AppsFlyer.Maui.Smoke.csproj
  (<AppsFlyerMauiVersion>). CI (rc-smoke.yml) templates it to the published RC, either by rewriting
  that literal or by passing -p:AppsFlyerMauiVersion=<X.Y.Z-rcN>. Restore fails with NU1101 until
  that RC is on the feed.
-->
## Package version

`AppsFlyer.Maui` is a `PackageReference` at the placeholder `7.0.4-rc.1`. CI templates the version before building. Override it without editing the file:

```bash
dotnet build samples/AppsFlyer.Maui.Smoke/AppsFlyer.Maui.Smoke.csproj -f net10.0-android \
  -p:AppsFlyerMauiVersion=<X.Y.Z-rcN>
```

To try a locally packed build, add the local feed at restore time:

```bash
dotnet build samples/AppsFlyer.Maui.Smoke/AppsFlyer.Maui.Smoke.csproj -f net10.0-android \
  -p:AppsFlyerMauiVersion=7.0.4-preview \
  -p:RestoreAdditionalProjectSources="$PWD/artifacts/local-feed"
```

## Isolation

- No `ProjectReference` to QA, TestApp, or `src/`. The only shared compile is a linked `samples/shared/E2eStatus.cs`.
- A local `Directory.Build.props` stops the repo-root props (version, analyzers, `AFCiNet10` paths) from applying.
- Imports `samples/GenerateSampleEnv.targets`, which reads `AF_DEV_KEY` and `AF_APPLE_APP_ID` from the repo-root `.env`. `AF_DEV_KEY` and `AF_APPLE_APP_ID` env vars win at runtime.

## Deep links

- Android: the `afqa-maui` intent filter on `MainActivity`; the plugin's lifecycle hooks forward the intent.
- iOS: `CFBundleURLTypes` in `Info.plist`. For `simctl launch ... -deepLinkURL <url>`, the app replays the URL through `PerformDeepLinking` after Start, which avoids the simulator's "Open in app?" prompt.
- ATT is never prompted, because CI can't dismiss the dialog.

## Build outputs

- Android: `bin/Debug/net10.0-android/com.appsflyer.engagement-Signed.apk`
- iOS simulator: `bin/Debug/net10.0-ios26.0/iossimulator-arm64/AppsFlyer.Maui.Smoke.app`

Run the plan from the repo root:

```bash
scripts/af-scenario-runner.sh --platform android --plan .af-smoke/rc-test-plan.json --build
```

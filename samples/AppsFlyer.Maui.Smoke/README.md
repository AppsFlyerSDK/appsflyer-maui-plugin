# AppsFlyer.Maui.Smoke

Post-publish RC smoke app for DELIVERY-135494. It behaves like the QA app contract and consumes `AppsFlyer.Maui` from a NuGet feed, so the plan runs against the published artifact instead of plugin source.

| | |
| :--- | :--- |
| App id | `com.appsflyer.engagement` (Android and iOS) |
| URL scheme | `afqa-maui://` |
| Log contract | `[AF_QA]...` lines: logcat tag `AF_QA` on Android; stdout and `Documents/af_qa_logs.txt` on iOS |
| Auto-run | Starts on first page appearance; no taps needed |
| Plan | `.af-smoke/rc-test-plan.json` (SMOKE-001..003) |

<!--
  The AppsFlyer.Maui version is a PLACEHOLDER (7.0.4-rc.1) in AppsFlyer.Maui.Smoke.csproj
  (<AppsFlyerMauiVersion>). CI (rc-smoke.yml) passes -p:AppsFlyerMauiVersion=<X.Y.Z-rcN> on restore
  and build. Restore fails with NU1101 until that RC is on the feed.
-->
## Package version

`AppsFlyer.Maui` is a `PackageReference` at the placeholder `7.0.4-rc.1`. CI passes the RC version with `-p:AppsFlyerMauiVersion`. Override it without editing the file:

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

- No `ProjectReference` to QA, TestApp, or `src/`. The harness (`MainPage`, `QaRunner`, `AfQaLogger`, `App`, `MauiProgram`, `E2eStatus`), platform entry points and manifests (`samples/shared/Platforms/{Android,iOS}/`), and icon/splash SVGs (`samples/shared/Resources/`) are shared with the QA app. Only the package reference and icon/splash tint color (`#1E6FFF`) differ.
- A local `Directory.Build.props` stops the repo-root props (version, analyzers, `AFCiNet10` paths) from applying.
- Imports `samples/shared/QaEnv.targets`, which reads `DEV_KEY` / `APP_ID` (or `AF_DEV_KEY` / `AF_APPLE_APP_ID`) from `samples/AppsFlyer.Maui.Smoke/.env`, else the repo-root `.env`. Launch env vars win at runtime. A missing key logs `[AF_QA][CONFIG]` and exits instead of failing the build.
- Logging is `AfQaLogger`: Android writes to logcat only (tag `AF_QA`); iOS writes stdout plus `Documents/af_qa_logs.txt`.

## Deep links

- Android: the `afqa-maui` intent filter on `MainActivity`; the plugin's lifecycle hooks forward the intent.
- iOS: `CFBundleURLTypes` in `Info.plist`. For `simctl launch ... -deepLinkURL <url>`, `AppDelegate` replays the URL through `OpenUrl` (the real scheme hook) five seconds after launch, which avoids the simulator's "Open in app?" prompt.
- ATT is never prompted, because CI can't dismiss the dialog.

## Build outputs

- Android: `bin/Debug/net10.0-android/com.appsflyer.engagement-Signed.apk`
- iOS simulator: `bin/Debug/net10.0-ios26.0/iossimulator-arm64/AppsFlyer.Maui.Smoke.app`

Run the plan from the repo root:

```bash
scripts/af-scenario-runner.sh --platform android --plan .af-smoke/rc-test-plan.json --build
```

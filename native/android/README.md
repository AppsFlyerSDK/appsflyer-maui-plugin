# Android native shim (MAUI)

Java facade over `AppsFlyerRpcHandler` that emits the iOS-shaped JSON envelope
`{id, result, error}` for the C# transport.

## Layout

- `shim/` — Android library module built by `@(AndroidGradleProject)` from
  `AppsFlyer.Maui.Bindings.Android`
- Entry type: `com.appsflyer.maui.AppsFlyerMauiShim`
  - `executeJson(request, callback)`
  - `setEventListener(listener)`
  - `setContextProvider(provider)`

## Dependencies

| Coordinate | Version | Notes |
|---|---|---|
| `com.appsflyer:af-android-plugin-bridge` | `7.0.13` | Maven Central |
| `com.appsflyer:af-android-sdk` | `7.0.4` | Pinned above bridge transitive `7.0.1` (bindings + shim) |
| `com.appsflyer:af-android-sdk-base` | `7.0.2` | Explicit `AndroidMavenLibrary` — needed to satisfy XA4241 (bridge still declares older transitive base) |
| `org.jetbrains.kotlin:kotlin-stdlib` | Maven `2.0.21` / NuGet `2.4.0.1` | Binding uses `Xamarin.Kotlin.StdLib` `2.4.0.1` (required by Integrity 1.6's restore graph) |
| `com.google.android.play:integrity` | Maven `1.3.0` / NuGet `1.6.0.4` | SDK POM asks for `1.3.0`. Binding uses `Xamarin.Google.Android.Play.Integrity` `1.6.0.4` (`1.3.0.x` has no `net10.0-android` assets) and sets `VerifyDependencies=false` on `af-android-sdk` so verification does not demand the exact Maven pin |

## Build / test

```bash
cd native/android
./gradlew :shim:testDebugUnitTest
```

## Risk R1 — Firebase coexistence

Kotlin stdlib and Play Integrity are resolved with Microsoft NuGets in
`AppsFlyer.Maui.Bindings.Android` so the binding does not ship a second copy of
those AARs. Apps that also use Firebase (or other Play Services) can still hit
version conflicts at restore/link time. Validate a Firebase sample before GA;
bump the Microsoft NuGet pins if the host app needs a newer Integrity/Kotlin
line.

---
id: F-063
name: Android Binding and Java Shim
type: buildAndPackaging
platform: android
status: active
last_verified: 2026-12-14
depends_on: []
---

## Business Purpose
Packages the Java shim plus the AppsFlyer Android bridge and SDK from Maven into the `AppsFlyer.Maui.Bindings.Android` NuGet so apps get native Android support with one package reference.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
At build / pack time.

---

## Call Chain
```
src/AppsFlyer.Maui.Bindings.Android/AppsFlyer.Maui.Bindings.Android.csproj
  → AndroidGradleProject native/android/build.gradle.kts (module :shim) → shim AAR, bound to C# (AppsFlyerMauiShim)
  → AndroidMavenLibrary (Bind=false, repo https://art.af-sdk.io/android/maven/):
      com.appsflyer:af-android-plugin-bridge 7.0.13
      com.appsflyer:af-android-sdk 7.0.4 (VerifyDependencies=false)
      com.appsflyer:af-android-sdk-base 7.0.2
  → PackageReference Xamarin.Kotlin.StdLib 2.4.0.1, Xamarin.Google.Android.Play.Integrity 1.6.0.4, Xamarin.AndroidX.Annotation
native/android/shim/build.gradle.kts mirrors the same Maven pins for the Gradle build and shim unit tests.
```

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui.Bindings.Android/AppsFlyer.Maui.Bindings.Android.csproj` | Binding project, Maven pins, NuGet dependencies |
| `native/android/shim/build.gradle.kts` | Shim Gradle build and pins |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Shim entry point |
| `native/android/shim/src/main/java/com/appsflyer/maui/RpcEnvelope.java` | Envelope builder |
| `scripts/native-pins.sh` | Native pin helper used by release scripts |

---

## Input / Output
| | |
|--|--|
| **Input** | Gradle + Maven artifacts. |
| **Output** | `AppsFlyer.Maui.Bindings.Android` NuGet. |

---

## Tests
`make test` runs `:shim:testDebugUnitTest` (`tests/android-shim/.../RpcEnvelopeTest.java`, `AppsFlyerMauiShimTest.java`); CI job `shim-test` in `.github/workflows/ci.yml`. Packaging is checked by RC E2E only.

---

## Known Limitations
- Pins live in two places (csproj and Gradle) and must be bumped together.
- `VerifyDependencies=false` on `af-android-sdk` because its POM asks for Play Integrity 1.3.0 while only 1.6.0.4 has a net10 TFM.
- Conflicts with Firebase / other Xamarin AndroidX packages in host apps are not validated (`docs/UPDATING.md`).

---

## Dependencies
```mermaid
flowchart LR
    F063["F-063 · Android Binding and Java Shim"]:::buildAndPackaging
    classDef buildAndPackaging fill:#7048E8,color:#fff
```

No runtime feature dependency: this is build-time tooling or the base layer that other features depend on.

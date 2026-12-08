# Ship a plugin update without breaking the public API

This guide is for an AppsFlyer SDK engineer who has to ship a new version of the .NET MAUI plugin and hasn't worked in this repo before. It covers native SDK bumps on both platforms, RPC schema changes, the plugin's own version, docs, and the release checks. Every path below is relative to the repo root.

## How the pieces fit

The plugin is a thin C# layer over the SDK 7 RPC bridge. C# never calls AppsFlyer SDK APIs directly; it sends JSON RPC requests to a native bridge on each platform.

```text
Android
  com.appsflyer:af-android-sdk + af-android-plugin-bridge   (https://art.af-sdk.io/android/maven/)
    -> native/android/shim (Gradle, AppsFlyerMauiShim.java)  builds an AAR
    -> src/AppsFlyer.Maui.Bindings.Android                   binds the AAR + bridge
    -> src/AppsFlyer.Maui/Platforms/Android                  AndroidRpcTransport (serial queue)

iOS
  native/ios/frameworks/lib/AppsFlyerLib.xcframework
  native/ios/frameworks/rpc-static/AppsFlyerRPC.xcframework (committed, static)
    -> src/AppsFlyer.Maui.Bindings.iOS                       binds AppsFlyerRPCBridge only
    -> src/AppsFlyer.Maui/Platforms/iOS                      IosRpcTransport

Shared
  schema/appsflyer-plugins-rpc-schema.json
    -> tools/RpcCodegen (run on demand: dotnet run --project tools/RpcCodegen)
    -> src/AppsFlyer.Maui/Generated/*.g.cs                   RpcMap + facade partials
    -> AppsFlyerSdk / AndroidApi / IosApi                    public facade
    -> RpcBridge.InvokeAsync -> RpcResolver (mappings, transforms) -> platform transport
```

At runtime, `RpcBridge.InvokeAsync` (in `src/AppsFlyer.Maui/Rpc/RpcBridge.cs`) looks up the schema method name in `RpcMap`, picks the wire name for the current platform, rewrites the parameters with `RpcResolver.ApplyMappings`, and sends the request. Native events come back as JSON and `RpcBridge.HandleNativeEventJson` turns them into C# events on `AppsFlyerSdk`.

## Before you start

- **.NET SDK.** `global.json` pins `10.0.403` (`rollForward: latestFeature`). The Makefile forces `DOTNET_ROOT=$HOME/.dotnet` when `~/.dotnet/dotnet` exists, because the system install at `/usr/local/share/dotnet` often has SDK 9 only. When you run `dotnet` by hand, put `~/.dotnet` first: `export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH`.
- **Xcode.** The iOS TFM is `net10.0-ios26.0`, pinned to match Xcode 26.0.1 (comment in `src/AppsFlyer.Maui.Bindings.iOS/AppsFlyer.Maui.Bindings.iOS.csproj`).
- **Android.** `ANDROID_HOME` defaults to `~/Library/Android/sdk`. `make run-android` boots the AVD `Medium_Phone_API_36.1` unless you pass `AVD=<name>`.
- **Credentials.** Copy `.env.example` to `.env` and set `AF_DEV_KEY` and `AF_APPLE_APP_ID`. The sample build fails without them. For `make update-schema`, uncomment and set the `# GH_TOKEN=` entry from `.env.example` (or use `gh auth login`).
- **Make targets.** Run `make help` to list them. `make test` runs the Android shim JVM tests, then the C# tests with coverlet coverage (results under `tests/AppsFlyer.Maui.Tests/TestResults`). For the C# tests alone, run `dotnet test tests/AppsFlyer.Maui.Tests`. `make build CONFIGURATION=Release` builds the solution in Release. `make smoke-android` and `make smoke-ios` run the sample app on a device and fail unless it reaches init, `GetSdkVersion`, and one SDK event (see "Run the device smoke tests").

## Update the Android native SDK

### Where the versions live

The source files are the truth; read the current pins with:

```bash
rg -n "af-android" native/android/shim/build.gradle.kts
rg -n "AndroidMavenLibrary" src/AppsFlyer.Maui.Bindings.Android/AppsFlyer.Maui.Bindings.Android.csproj
rg -n "com.android.library" native/android/build.gradle.kts
```

The shim pins the bridge and SDK as `api` dependencies. The binding csproj pins the same bridge and SDK plus `af-android-sdk-base`, all with `Bind="false"` (the SDK item also sets `VerifyDependencies="false"`). `native/android/build.gradle.kts` pins the Android Gradle Plugin.

All `com.appsflyer` artifacts come from `https://art.af-sdk.io/android/maven/`, a public CloudFront proxy in front of AWS CodeArtifact that needs no credentials. `native/android/settings.gradle.kts` routes the `com.appsflyer` group there exclusively (`exclusiveContent`), and everything else still comes from `google()` and `mavenCentral()`. The binding csproj points its `AndroidMavenLibrary` items at the same URL through the `AFMavenRepository` property, so change both places together. `settings.gradle.kts` holds no versions. `Transforms/Metadata.xml` holds no versions either; it maps the Java package `com.appsflyer.maui` to the managed namespace `AppsFlyer.Maui.Bindings.Android`. You only touch it if you rename the shim package.

### Steps

1. Change the bridge and SDK versions in `native/android/shim/build.gradle.kts`.
2. Change the same versions on the `AndroidMavenLibrary` items in the Android binding csproj. The Gradle and MSBuild pins must match.
3. Look up the `af-android-sdk-base` version that the new `af-android-sdk` POM declares and set the `af-android-sdk-base` pin to it. Without this item the build fails with XA4241, because the bridge POM still pulls an older sdk-base through its transitive SDK `7.0.1`. For RC cuts, `scripts/rc-prep-natives.sh` resolves this from the POM; locally, check `https://art.af-sdk.io/android/maven/com/appsflyer/af-android-sdk/<version>/af-android-sdk-<version>.pom`.
4. If the bridge's API changed, update `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java`. It calls the four-argument `AppsFlyerRpcHandler` constructor (context provider, event notifier, `AppsFlyerLib.getInstance()`, `new JsonRpcRequestParser()`) and uses `RpcErrorCodes.SDK_NOT_INITIALIZED` and `RpcErrorCodes.INTERNAL_ERROR`.
5. Update the pins in "Keep the NuGet pins aligned" below if the Kotlin, Play Integrity, or AndroidX pins moved.
6. Run `make test`. It runs `./gradlew :shim:testDebugUnitTest` in `native/android`; the tests live in `tests/android-shim/src/test/java` (`RpcEnvelopeTest`, `AppsFlyerMauiShimTest`). `RpcEnvelopeTest` and the C# `RpcBridgeTests` both assert against `tests/contract/android-sdk-error.json`, the exact envelope the shim sends for an SDK error. If the new bridge changes that shape, both sides fail; update the fixture and `RpcBridge.TryGetSdkCode` together.
7. Run `make build`. You don't rebuild the AAR by hand: the `AndroidGradleProject` item in the binding csproj builds `native/android` module `shim` into an AAR and binds it during the binding build.
8. Run `make smoke-android` and confirm the `sdkVersion` line shows the new SDK version. For a manual look, `make run-android` and `adb logcat -s AFTestApp:I DOTNET:I` still work.

### Keep the NuGet pins aligned

The binding pulls Kotlin and Play Integrity from Microsoft NuGets instead of Maven AARs: `Xamarin.Kotlin.StdLib 2.4.0.1`, `Xamarin.Google.Android.Play.Integrity 1.6.0.4`, and `Xamarin.AndroidX.Annotation 1.10.0.1`. `src/AppsFlyer.Maui/AppsFlyer.Maui.csproj` sets the `Microsoft.Maui.Core` floor to `10.0.0` and pins AndroidX for the android TFM to align with MAUI `10.0.110`: `Xamarin.AndroidX.Fragment.Ktx 1.9.0`, `Xamarin.AndroidX.Lifecycle.LiveData 2.11.0.1`, `Xamarin.AndroidX.Lifecycle.Process 2.11.0.1`, and `Xamarin.AndroidX.Collection.Ktx 1.6.0.1`. If a new SDK drags in newer AndroidX packages and restore fails with NU1107, or R8 reports duplicate classes such as `FragmentKt`, bump these pins in `src/AppsFlyer.Maui/AppsFlyer.Maui.csproj`.

Min API level is 23 in every layer: the shim (`minSdk` in `native/android/shim/build.gradle.kts`), the Android binding, `AppsFlyer.Maui`, and the samples (`SupportedOSPlatformVersion`). `androidx.tracing` in the SDK graph declares minSdk 23, so a lower floor conflicts with the SDK graph. When you change one layer, change all of them.

## Update the iOS native SDK

The two static XCFrameworks are committed under `native/ios/frameworks/`, so `dotnet pack` ships them without a fetch step. `native/ios/VERSIONS.md` pins AppsFlyerLib and AppsFlyerRPC (`rg -n "AppsFlyerLib|AppsFlyerRPC" native/ios/VERSIONS.md`) and documents the refresh command. For an RC, pass `ios_lib_version` and `ios_rpc_version` to `rc-release.yml` and its `prepare-ios` job runs step 1 on a `macos-15` runner and commits the result to the release branch (see the [release manual](RELEASE_USER_MANUAL.md#ios-framework-verification)). Steps 2 and 3 are for local work, or to check a new RPC version before you dispatch.

1. Run `IOS_LIB=<tag> IOS_RPC=<tag> bash scripts/rc-prep-natives.sh` on macOS. It downloads the static zips only (skipping the Dynamic and Strict variants) into the gitignored `_zips/` folder, replaces both XCFramework trees, verifies their Apple code signatures and the `AppsFlyerRPCBridge` symbol, and updates `native/ios/VERSIONS.md`.
2. Check the bridge header. The iOS binding binds one class, `AppsFlyerRPCBridge`, with `shared`, `executeJson:completion:`, and `setEventHandler:`, under the Swift runtime name `_TtC12AppsFlyerRPC18AppsFlyerRPCBridge`. Compare it with the new header:

   ```bash
   rg -n "AppsFlyerRPCBridge|executeJson|setEventHandler" \
     native/ios/frameworks/rpc-static/AppsFlyerRPC.xcframework/ios-arm64/AppsFlyerRPC.framework/Headers/AppsFlyerRPC-Swift.h
   ```

   If anything moved, update `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs`. If the mangled class name changes, also update the `-u _OBJC_CLASS_$__TtC12AppsFlyerRPC18AppsFlyerRPCBridge` link flag in `src/AppsFlyer.Maui.Bindings.iOS/AppsFlyer.Maui.Bindings.iOS.csproj`. New schema methods never need binding changes, because every call goes through `executeJson`.
3. Run `make smoke-ios`. It builds the sample, boots the first available iPhone simulator if none is booted, and checks the same steps as on Android. `make run-ios` launches the app for a manual look.

Keep the iOS minimum at 15.0. `SupportedOSPlatformVersion` is 15.0 in the iOS binding, `AppsFlyer.Maui`, and the sample. AppsFlyerRPC uses Swift actors, and on iOS 13 the weak-linked `libswift_Concurrency` crashed with SIGSEGV. Native linking settings (`Kind=Static`, `ForceLoad=True`, `SmartLink=False`, `IsCxx=true`, `-ObjC`) live on the `NativeReference` items in the iOS binding csproj. The build writes them into the manifest inside `AppsFlyer.Maui.Bindings.iOS.resources.zip`, so NuGet consumers link the same way. To check after a change, `dotnet pack` the binding and run `unzip -p` on the nupkg's `.resources.zip`, then on its `manifest`.

## Change the RPC schema

### Pull and regenerate

`make update-schema` runs `tools/RpcCodegen/update-schema.sh` and `dotnet run --project tools/RpcCodegen`, downloading the schema from the private repo `appsflyerrnd/appsflyer-plugins-rpc-schema` through `gh api` (`gh auth login`, or `GH_TOKEN` / `GITHUB_TOKEN` in `.env` or your shell) and regenerating `Generated/*.g.cs`. Invoking `tools/RpcCodegen/update-schema.sh` directly writes only `schema/appsflyer-plugins-rpc-schema.json` without running the generator. After `make update-schema` finishes, commit the schema and changed `Generated/*.g.cs` files, then run `make test`. Set `SCHEMA_REF` (default `main`) to a tag or commit when you want a reproducible pull, because `main` moves.

You don't need the script to regenerate. Edit `schema/appsflyer-plugins-rpc-schema.json` and run `dotnet run --project tools/RpcCodegen` yourself. Builds never run the generator, so a stale `Generated/` shows up as a failing `OutputMatchesCommittedGeneratedFilesByteForByte` test, not a build error.

### What the codegen does

`tools/RpcCodegen/Program.cs` reads the schema and does this on every run:

- Parses every method, sorts by name, and throws unless the method count equals `ExpectedMethodCount` (84 today).
- Writes `RpcMap.g.cs` for all methods: wire name per platform plus mappings.
- Builds a facade for every method that isn't in `HandExposed` or `NotExposed`. Methods with both `rpc.android.method` and `rpc.ios.method` go to `AppsFlyerSdk.Rpc.g.cs`. Android-only methods go to `AndroidApi.Rpc.g.cs` and iOS-only methods go to `IosApi.Rpc.g.cs`. On the other platform those methods have no wire name in `RpcMap`, so `RpcBridge` fails the returned task with `PlatformNotSupportedException`.
- Stamps `// schemaVersion <x>` at the top of all four files. Today that's `1.2.0`.

All four generated files are committed. Running the generator after a schema edit rewrites them, so commit them in the same change as the schema.

### A new method in the schema

The build fails first: the codegen throws `Expected 84 methods, got 85`. Bump `ExpectedMethodCount` in `Program.cs`. After that, the method gets a facade automatically. The name is the schema name in PascalCase (`setCustomerUserId` becomes `SetCustomerUserId`), and the signature comes from `publicApi`:

| `publicApi` type | C# type |
| --- | --- |
| `string` | `string` |
| `boolean` | `bool` |
| `integer` | `int` |
| `number` | `double` |
| `array` of `string` | `IEnumerable<string>` |
| `object` with `additionalProperties: { type: string }` | `IReadOnlyDictionary<string, string>` |
| any other `object` | `IReadOnlyDictionary<string, object?>` |
| `oneOf` with a `string` branch | `string` |

A type union with `null` (for example `["object", "null"]`) makes a required parameter nullable. Required parameters come first in schema order; optional ones move to the end. An optional `boolean` with a `default` becomes `bool name = <default>`, and one without a `default` becomes `bool? name = null`; any other optional parameter becomes `T? name = null`. Every facade ends with `CancellationToken cancellationToken = default`. The result maps `string` to `Task<string?>`, `boolean` to `Task<bool>`, and `null` to `Task`. For example, `logEvent` generates:

```csharp
public Task LogEvent(string eventName, IReadOnlyDictionary<string, object?>? eventValues = null, bool awaitResponse = false, CancellationToken cancellationToken = default)
```

If a parameter or result type isn't in that list, the generator throws `unsupported publicApi type` or `unsupported publicApi result`. You have three choices:

- **Extend the mapping** in `Declare`, `JsonType`, or the result switch in `Facade`, when the new type is generic enough to reuse.
- **Hand-write it.** Add `["<schemaName>"] = "<Class>.<Method>"` to `HandExposed` and write the method in `AppsFlyerSdk.cs` (`AppsFlyerSdk` / `AndroidApi` / `IosApi`), calling `_bridge.InvokeAsync("<schemaName>", RpcJson.Object(("<publicApi name>", value), ...), cancellationToken)`. `ValidateAndLogInAppPurchase` (custom `PurchaseDetails` model, returns `JsonElement`) is the pattern to copy.
- **Don't expose it.** Add the name to `NotExposed` in `tools/RpcCodegen/Program.cs` and to the "Not exposed" table in `docs/MAUI_API.md`.

Codegen errors for missing keys and unsupported types start with the schema method name and name the parameter or key at fault, for example `setAttributionWindow: param 'windowDays': unsupported publicApi type 'date'` or `setCurrencyCode: missing 'publicApi'`. A value with the wrong JSON shape (say, a string where an object belongs) fails with System.Text.Json's own `InvalidOperationException`, which doesn't name the method. The generator builds all four files in memory and writes them only after every one succeeds, so a failed run leaves `Generated/` exactly as it was.

Two test classes guard this:

- `FacadeCoverageTests` reflects on every `HandExposed` target such as `AppsFlyerSdk.UpdateUninstallToken` and fails if the method is missing or has the wrong visibility.
- `RpcCodegenTests` runs the generator against a temp copy of the schema. It covers how a new entry is generated, schema input that must fail the build, and the pinned output for the real schema. `ExclusionListsHold` fails if a schema method is in none of `HandExposed`, the generated facades, and `NotExposed`, or if `RpcMap` doesn't hold exactly the schema's methods.

Also add the method to `docs/MAUI_API.md` and bump `ExpectedMethodCount` in `tools/RpcCodegen/Program.cs`. Signature drift is caught by `OutputMatchesCommittedGeneratedFilesByteForByte` (see "A parameter or signature change on an existing method").

### A wire name or mapping change

Changes to `rpc.android.method`, `rpc.ios.method`, or `mappings` only flow into `Generated/RpcMap.g.cs`; public signatures don't change. A mapping entry has `from` (the `publicApi` property), an optional `path` (a single key, not a full JSON pointer), an optional `transform`, and an optional `valueMap`. For string values, `valueMap` wins over `transform`.

The codegen rejects a malformed entry instead of skipping it. `from` must name a property of `publicApi.parameters`, so a typo such as `"from": "windowDay"` fails the build. `path` and `transform` must be strings, and every `valueMap` value must be a string. A platform with mappings must have an `rpc.<platform>` entry. To mark a platform unsupported, set `rpc.<platform>` to `null`. A platform object without a non-empty `method` is an error, and so are a method with no platform at all and a duplicate method name.

Transforms live in the `spec.Transform` switch in `src/AppsFlyer.Maui/Rpc/RpcProtocol.cs` (`RpcResolver`). Four exist: `androidLogLevel`, `androidPurchaseType`, `iosPurchaseType`, and `iosMediationNetwork`. The schema also names `androidMediationNetwork` (on `logAdRevenue`), which has no C# branch and passes values through unchanged when `valueMap` doesn't match. Unknown transform names never fail the build, so when the schema adds a transform that changes values, add a branch and a test in `tests/AppsFlyer.Maui.Tests/RpcResolverTests.cs`.

Some aliases are pinned by tests on purpose. `RpcCodegenTests.WireAliasesMatchSchema` covers `enableDebug` on iOS, `registerDeepLinkListener`, and `unregisterDeepLinkListener`. `FacadePayloadTests` covers `init`, `updateServerUninstallToken`, and the `generateInviteLink` and `validateAndLogInAppPurchase` payloads on both platforms. `RpcResolverTests` covers the Android `enableDebug` mapping and the `setLogLevel` transform. If the schema changes one of those intentionally, update the test in the same change. If it changed unintentionally, the test failure is your warning.

Hand-written facades build their own parameters, so review them when their schema entries change. `GenerateInviteLink` renames `CustomerId` to `referrerCustomerId` and adds `awaitResponse` on Android, and `Init` adds `appId` only on iOS.

### A parameter or signature change on an existing method

This is where you can break customers. Renaming a property, changing its type, flipping required to optional, or changing the result type changes the generated public signature. Adding an optional parameter is source compatible but binary breaking. Two tables in `Program.cs` control the output (and `CsName` special-cases `enableDebug` -> `SetDebug`):

- `ParamOverrides` replaces one parameter declaration, keyed `"<method>.<param>"`, for example `"setDeepLinkTimeout.timeout"` stays `long timeout` and `"stop.shouldStop"` stays `bool shouldStop = true`. The identifier in the override must equal the schema property name, because the generated call passes `RpcJson.Object(("<schema name>", <identifier>), ...)`. If the schema drops that property, the override goes silently unused, so delete it.
- `InternalFacades` generates `internal` methods that only `UseAppsFlyer` lifecycle hooks and `AppsFlyerSdk.Init` call: `collectDataFromLauncherActivity`, `continueUserActivity`, `handleLaunchOptions`, `handleOpenUrl`, and `setPluginInfo`.

Add an override when you need to keep an existing public signature stable against a schema change. Remove it when you've decided to take the break. Diff the generated facades before and after every schema update:

```bash
cp -R src/AppsFlyer.Maui/Generated /tmp/Generated.before
make update-schema
dotnet build src/AppsFlyer.Maui/AppsFlyer.Maui.csproj -f net10.0
diff -ru /tmp/Generated.before src/AppsFlyer.Maui/Generated
```

Any change in `AppsFlyerSdk.Rpc.g.cs`, `AndroidApi.Rpc.g.cs`, or `IosApi.Rpc.g.cs` is a public API change. Treat it as a versioned change: bump the plugin version, update `docs/MAUI_API.md`, and call it out in the release notes.

`RpcCodegenTests.OutputMatchesCommittedGeneratedFilesByteForByte` pins the full generated output. If the change is intended, commit the regenerated `Generated/*.g.cs` files, bump the plugin version, and update release notes / `docs/MAUI_API.md`. If it isn't intended, add a `ParamOverrides` entry (or a `CsName` rule) until the regenerated files match again.

### A method removed from the schema

The generated facade disappears, which is a breaking change, and `ExpectedMethodCount` must go down. Remove the name from every list that mentions it: `HandExposed`, `ParamOverrides`, `InternalFacades`, and `NotExposed` in `tools/RpcCodegen/Program.cs`. If a test pins it (see "A wire name or mapping change"), remove that assertion. A hand-written facade for a removed method still compiles, but at runtime `RpcMap` has no wire name, so the call throws `PlatformNotSupportedException`. Delete it, or keep a hand-written `[Obsolete]` shim if you need a deprecation cycle.

### New native events or callbacks

The codegen ignores `callbackMappings` and `events`. `RpcBridge.HandleNativeEventJson` in `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` hardcodes the native names: `onConversionDataSuccess`, `onConversionDataFail`, `onDeepLinking` (Android), `onDeepLinkReceived` (iOS), and `onSessionReady`. Anything else is dropped. A new event needs:

- A `case` per native name in `HandleNativeEventJson` and an `Action<T>` property on `RpcBridge`.
- An event args class next to the others in `src/AppsFlyer.Maui/Models.cs`.
- A `ReplayEvent<T>` field, a public `event` with `add`/`remove` accessors on `AppsFlyerSdk` (copy `SessionReady`), and an `_bridge.<Action>` assignment in the `AppsFlyerSdk` constructor (same pattern as `_bridge.SessionReady = ...`). `ReplayEvent` keeps the last payload that fired with no subscriber and replays it once to the first subscriber, so apps that subscribe after `Init` don't miss conversion data. Add a replay case to `EventPipelineTests`.
- A `Register*Listener` facade if the schema adds a register method. Codegen emits parameterless `register*Listener` facades into `AppsFlyerSdk.Rpc.g.cs` automatically; add an entry to `HandExposed` only when the signature needs custom types.
- A case in `tests/AppsFlyer.Maui.Tests/EventPipelineTests.cs` and an entry under "C# events" in `docs/MAUI_API.md`.

### A schema version bump with no API changes

Run `make update-schema` and the build from the snippet above, confirm the `diff -ru` shows only the `// schemaVersion` header lines and `RpcMap.g.cs` changes, run `dotnet test tests/AppsFlyer.Maui.Tests`, and commit the schema with the regenerated files.

## Run the device smoke tests

`make smoke-android` and `make smoke-ios` replace the manual "launch the sample and read the logs" check. Each one builds the sample (needs `.env`), boots a device if none is running (AVD `Medium_Phone_API_36.1` unless you pass `AVD=<name>`, or the first available iPhone simulator), installs the app, and launches it in smoke mode. Pass `SKIP_BUILD=1` to reuse the last build.

In smoke mode `samples/AppsFlyerTestApp/TestAppRunner.cs` runs its normal flow and logs one marker per step:

```text
AF_SMOKE step=init ok
AF_SMOKE step=sdkVersion ok value=version: 7.0.4 (build 4821)
AF_SMOKE step=event ok name=SessionReady
AF_SMOKE RESULT=PASS
```

The event step passes on the first of `SessionReady`, `ConversionDataReceived`, or `ConversionDataFailed`. Any exception, or an empty `GetSdkVersion` or `GetAppsFlyerUID`, logs `AF_SMOKE RESULT=FAIL reason=<type>: <message>`. If no event arrives within 90 seconds, the app logs `RESULT=FAIL reason=timeout after 90s`. The target waits up to `SMOKE_TIMEOUT` seconds (default 180) for a `RESULT` line, prints only the `AF_SMOKE` lines, and exits non-zero unless it saw `RESULT=PASS`. The smoke log is written to `artifacts/smoke/android.log` or `artifacts/smoke/ios.log` (iOS stdout stays in `artifacts/smoke/ios-stdout.log`).

Smoke mode is switched on differently per platform. iOS gets `AF_SMOKE=1` from `SIMCTL_CHILD_AF_SMOKE=1 xcrun simctl launch`. Android has no launch environment, so the target passes `--es af_smoke 1` and `Platforms/Android/MainActivity.cs` sets `TestAppRunner.SmokeMode` before `base.OnCreate`. A normal launch never logs `AF_SMOKE` lines.

The smoke run talks to the real AppsFlyer backend with the dev key from `.env`, so it needs network access. Each run calls `Start` and logs an `af_maui_acceptance` event against that app.

## Bump the plugin version

- `Directory.Build.props`: `<Version>7.0.4-preview</Version>`. This is the only MSBuild version; the three package csprojs don't set their own, so it covers `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, and `AppsFlyer.Maui.Bindings.iOS`.
- `README.md`: the status line that lists the package version.

At runtime `Init` calls `setPluginInfo` with `plugin = "xamarin"` and `pluginVersion` from the assembly's informational version (build metadata after `+` stripped), so the value in `Directory.Build.props` is what native reports.

## Update the docs

- `docs/MAUI_API.md` is the public API reference. It groups methods under "Android and iOS APIs", "Android-only APIs", and "iOS-only APIs", followed by "Events and deep linking", "Not exposed", and "Exceptions", with a table of contents at the top. Update the section and the TOC link whenever the public surface changes.
- `README.md`: version, requirements, and quick start.
- `native/ios/VERSIONS.md` whenever iOS native pins move.

## Release checklist

- Regenerate: `make update-schema` if the schema changed, and confirm `ExpectedMethodCount` and the `Generated/` diff.
- Shim and C# tests with coverage: `make test`.
- Library, all TFMs (`net10.0`, `net10.0-android`, `net10.0-ios26.0`): `dotnet build src/AppsFlyer.Maui/AppsFlyer.Maui.csproj`.
- Full solution, including the sample: `make build`.
- Device smoke on both platforms: `make smoke-android` and `make smoke-ios`. Deep links aren't covered by the smoke run; test one by hand with `make run-android` or `make run-ios` when deep-link code or the native SDK changed.
- Packages: `make pack` writes three nupkgs to `artifacts/local-feed`, then restores `AppsFlyer.Maui` from that feed into a throwaway `net10.0` project under `artifacts/packproof` and builds it.
- Docs: `docs/MAUI_API.md`, `README.md`, native version files.
- Commit the schema, `Generated/`, and any native framework trees together.

## Gotchas

- **The pinned SDK lives in `~/.dotnet`.** The Makefile prefers it over `DOTNET_ROOT`. Run the generator with that same SDK (`dotnet run --project tools/RpcCodegen`) so output matches CI.
- **The schema repo is private.** The script fails with "Failed to download schema" only when neither `gh auth` nor `GH_TOKEN`/`GITHUB_TOKEN` is available.
- **Generated files stay committed and regenerate on demand.** Builds never run the generator. `dotnet run --project tools/RpcCodegen` rewrites only changed files in `Generated/`; a failure such as a method-count mismatch stops that run and leaves `Generated/` untouched.
- **The library is trim and AOT checked.** `IsAotCompatible` is on and warnings are errors, so reflection-based `JsonSerializer` calls (anonymous objects, `SerializeToElement(value, value.GetType())`) fail the build with IL2026/IL3050. Build parameters with `RpcJson`. It turns values into JSON without reflection, maps NaN and Infinity to 0, and sends enums and unknown objects as their invariant string. After a MAUI upgrade, confirm `EnableTrimAnalyzer` is `true` and `SuppressTrimAnalysisWarnings` is `false`: `dotnet msbuild src/AppsFlyer.Maui/AppsFlyer.Maui.csproj -getProperty:EnableTrimAnalyzer -getProperty:SuppressTrimAnalysisWarnings -p:TargetFramework=net10.0-ios26.0 -p:Configuration=Release`. A clean build alone won't tell you, because a disabled analyzer reports nothing.
- **`NotExposed` in `tools/RpcCodegen/Program.cs` is the single source for intentional gaps.** Codegen and `RpcCodegenTests` share `Program.NotExposed` directly.
- **The Android RPC queue must stay FIFO.** `AndroidRpcTransport` offloads blocking shim `executeJson` calls onto the thread pool via `Task.Run`, while `AndroidRpcExecutor` (`SemaphoreSlim(1,1)`) serializes one call at a time so `setPluginInfo` reaches native before `init` during `Init`. `AndroidRpcExecutorTests` guards serial gating and completion order; don't add parallelism.
- **Warnings are errors.** `Directory.Build.props` sets `TreatWarningsAsErrors`, so a codegen change that emits a warning fails the build.
- **PR CI skips Android and iOS .NET workloads.** `.github/workflows/ci.yml` runs `make ci-lint`, `make ci-build`, `make ci-test`, the Android shim JVM tests (`shim-test`), and `scripts/test-*.sh` on Ubuntu without mobile workloads. Run `make build`, `make test`, `make smoke-android`, and `make smoke-ios` locally before you merge.
- **Repacking the same version.** `make pack` cleans `artifacts/local-feed` and restores into an isolated `artifacts/packproof/packages` folder. If you test a repacked version in another project without `--packages`, NuGet caches by ID and version in `~/.nuget/packages`, so delete `~/.nuget/packages/appsflyer.maui/<version>` (and the two binding folders) first.
- **`PKIX path building failed` on `art.af-sdk.io`.** On a laptop behind AppsFlyer's TLS inspection, the certificate chain ends at `AppsFlyerRootCA`. The binding build runs Gradle with the JDK in `JavaSdkDirectory`, and if that JDK's `cacerts` doesn't hold the corporate root, the AAR downloads fail. Import the root into that JDK, or build with `-p:JavaSdkDirectory=<a JDK that trusts it>`. CI runners see the real certificate and aren't affected.
- **Firebase coexistence is unvalidated.** Apps using Firebase or other Play Services can hit Kotlin or Integrity conflicts. Validate a Firebase sample before GA.

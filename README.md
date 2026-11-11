# AppsFlyer MAUI plugin

Official AppsFlyer SDK plugin for .NET MAUI (Android + iOS), built on the SDK 7 RPC bridge.

**Status:** Phase 1 / preview. The managed RPC client is still `internal` (`InternalsVisibleTo` for the sample). Package IDs: `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS` at `7.0.0-preview.1`.

## Requirements

- .NET 10 SDK with MAUI workload
- Android API 23+
- iOS 15.0+ (Swift concurrency; static XCFrameworks)
- Xcode with the matching iOS platform pack (`net10.0-ios26.0` in this tree)

## Quick start

```bash
cp .env.example .env   # set AF_DEV_KEY / AF_APPLE_APP_ID
make restore
make build
make run-android       # or: make run-ios
```

Sample app: `samples/AppsFlyerTestApp`. Credentials stay in `.env` (gitignored); build emits `SampleEnv.g.cs`.

## Layout

| Path | Role |
| --- | --- |
| `src/AppsFlyer.Maui` | Managed RPC client + platform transports |
| `src/AppsFlyer.Maui.Bindings.Android` | Android Java shim + AF SDK AARs |
| `src/AppsFlyer.Maui.Bindings.iOS` | iOS ObjC / Swift RPC bridge bindings |
| `native/` | Android shim sources; iOS XCFramework fetch notes |
| `samples/AppsFlyerTestApp` | Runtime acceptance sample |
| `samples/PackProof` | PackageReference restore-only proof |

## Pack (local feed)

```bash
make pack
make packproof
```

iOS frameworks under `native/ios/frameworks/` are gitignored. Fetch them before pack (see `native/ios/README.md` / `VERSIONS.md`); otherwise the iOS nupkg may ship without native binaries.

## License

MIT. See [LICENSE](LICENSE).

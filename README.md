# AppsFlyer MAUI plugin

Official AppsFlyer SDK plugin for .NET MAUI (Android + iOS), built on the SDK 7 RPC bridge.

**Status:** Phase 1 / preview. The managed RPC client is still `internal` (`InternalsVisibleTo` for the sample). Package IDs: `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS` at `7.0.4-preview`.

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

## Docs

- [API reference](Docs/MAUI_API.md)

## Layout

| Path | Role |
| --- | --- |
| `src/AppsFlyer.Maui` | Managed RPC client + platform transports |
| `src/AppsFlyer.Maui.Bindings.Android` | Android Java shim + AF SDK AARs |
| `src/AppsFlyer.Maui.Bindings.iOS` | iOS ObjC / Swift RPC bridge bindings |
| `native/` | Android shim sources; committed iOS XCFrameworks |
| `samples/AppsFlyerTestApp` | Runtime acceptance sample |
| `samples/PackProof` | PackageReference restore-only proof |

## Pack (local feed)

```bash
make pack
make packproof
```

iOS XCFrameworks under `native/ios/frameworks/` are committed in-repo (same model as XamariniOSBinding) so the iOS nupkg ships with native binaries. Refresh pins via `native/ios/VERSIONS.md` when bumping native SDKs.

## License

MIT. See [LICENSE](LICENSE).

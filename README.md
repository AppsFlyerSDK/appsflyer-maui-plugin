# AppsFlyer MAUI plugin

Official AppsFlyer SDK plugin for .NET MAUI (Android + iOS), built on the SDK 7 RPC bridge.

**Status:** preview. Package IDs: `AppsFlyer.Maui`, `AppsFlyer.Maui.Bindings.Android`, `AppsFlyer.Maui.Bindings.iOS` at `7.0.4-preview`.

## Requirements

- .NET 10 SDK with MAUI workload
- Android API 23+
- iOS 15.0+ (Swift concurrency; static XCFrameworks)
- Xcode with the matching iOS platform pack (`net10.0-ios26.0` in this tree)

## Quick start

```bash
cp .env.example .env   # set AF_DEV_KEY and AF_APPLE_APP_ID
make run-android       # or: make run-ios
```

## Docs

- [API reference](docs/MAUI_API.md)
- [Ship a plugin update](docs/UPDATING.md): architecture, native SDK bumps, schema changes, smoke tests, packing, and the release checklist
- [Android native dependencies](native/android/README.md)
- [iOS native versions](native/ios/VERSIONS.md)

## License

MIT. See [LICENSE](LICENSE).

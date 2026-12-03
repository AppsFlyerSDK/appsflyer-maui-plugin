# iOS native XCFramework versions

Pinned for AppsFlyer.Maui iOS bindings (product path: static only). Trees under `frameworks/` are committed; use this file when refreshing pins. Refresh them locally on macOS with `IOS_LIB=<tag> IOS_RPC=<tag> scripts/rc-prep-natives.sh`, then commit. `rc-release.yml` has no iOS inputs because Ubuntu runners can't codesign.

| Component | Version | Release |
| --- | --- | --- |
| AppsFlyerLib | 7.0.4 | https://github.com/AppsFlyerSDK/AppsFlyerFramework/releases/tag/7.0.4 |
| AppsFlyerRPC | 7.0.41 | https://github.com/AppsFlyerSDK/appsflyer-apple-rpc/releases/tag/7.0.41 |

## Expected layout

```text
native/ios/frameworks/
  lib/AppsFlyerLib.xcframework
  rpc-static/AppsFlyerRPC.xcframework
```

## Refresh (when bumping native SDKs)

```bash
IOS_LIB=<tag> IOS_RPC=<tag> bash scripts/rc-prep-natives.sh
```

## Verification (`scripts/rc-prep-natives.sh`)

- **Team ID:** both XCFrameworks must be signed by AppsFlyer's Apple team `6UQAD4B3U2` (`codesign --verify --strict -R` with the Apple Root CA anchor `=anchor apple generic`, then a `TeamIdentifier=` match). The script keeps this value in `AF_TEAM_ID`; change it in one place if AppsFlyer rotates teams.
- **Symbol coupling:** the iOS binding binds the Swift class `_TtC12AppsFlyerRPC18AppsFlyerRPCBridge`. After each refresh the script runs `nm -gU` on every slice of `AppsFlyerRPC.xcframework` and requires `_OBJC_CLASS_$__TtC12AppsFlyerRPC18AppsFlyerRPCBridge`. If an RPC bump renames the class or module, the script fails; update all three places together: `ApiDefinition.cs` (`[BaseType(..., Name = ...)]`), the `-u` linker flag in `src/AppsFlyer.Maui.Bindings.iOS/AppsFlyer.Maui.Bindings.iOS.csproj`, and `RPC_BRIDGE_SYMBOL` in `scripts/rc-prep-natives.sh`.
- **Optional SHA pins:** the script doesn't pin zip checksums. To add them, record `shasum -a 256` of each downloaded zip next to the version in the table above and compare in `refresh_ios` before unzipping.

## Asset notes

- `AppsFlyerLib.xcframework.zip` unpacks to a **static** XCFramework (`current ar archive`). Prefer this over `AppsFlyerLib-Dynamic.xcframework.zip`.
- RPC static zip: `AppsFlyerRPC-static.xcframework.zip` → `AppsFlyerRPC.xcframework`.
- Skip Strict / Dynamic assets for the shipping binding.
- `frameworks/_zips/` is gitignored.

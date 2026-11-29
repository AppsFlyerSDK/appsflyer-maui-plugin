# iOS native XCFramework versions

Pinned for AppsFlyer.Maui iOS bindings (product path: static only). Trees under `frameworks/` are committed; use this file when refreshing pins. RC-PREP can refresh them via `scripts/rc-prep-natives.sh` when `ios_lib_version` / `ios_rpc_version` are set on `rc-release.yml`.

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
(
  mkdir -p native/ios/frameworks/_zips
  cd native/ios/frameworks/_zips

  gh release download 7.0.4 --repo AppsFlyerSDK/AppsFlyerFramework \
    --pattern "AppsFlyerLib.xcframework.zip" --clobber

  gh release download 7.0.41 --repo AppsFlyerSDK/appsflyer-apple-rpc \
    --pattern "AppsFlyerRPC-static.xcframework.zip" --clobber
)
```

```bash
cd native/ios/frameworks
rm -rf lib/AppsFlyerLib.xcframework rpc-static/AppsFlyerRPC.xcframework
unzip -q _zips/AppsFlyerLib.xcframework.zip -d lib/
unzip -q _zips/AppsFlyerRPC-static.xcframework.zip -d rpc-static/
# Some RPC zips unpack as AppsFlyerRPC-static.xcframework; the product path is AppsFlyerRPC.xcframework.
if [[ ! -d rpc-static/AppsFlyerRPC.xcframework && -d rpc-static/AppsFlyerRPC-static.xcframework ]]; then
  mv rpc-static/AppsFlyerRPC-static.xcframework rpc-static/AppsFlyerRPC.xcframework
fi
```

## Verification (`scripts/rc-prep-natives.sh`)

- **Team ID:** both XCFrameworks must be signed by AppsFlyer's Apple team `6UQAD4B3U2` (`codesign --verify --strict`, then `TeamIdentifier=` match). The script keeps this value in `AF_TEAM_ID`; change it in one place if AppsFlyer rotates teams.
- **Fail closed:** if `codesign` is missing (Linux, minimal CI image), the script exits 1. Set `ALLOW_UNVERIFIED_XCFRAMEWORKS=1` to skip signature and `nm` checks. Don't set it for release builds.
- **Symbol coupling:** the iOS binding registers the Swift class `_TtC12AppsFlyerRPC18AppsFlyerRPCBridge`. After each refresh the script runs `nm -gU` on every slice of `AppsFlyerRPC.xcframework` and requires `_OBJC_CLASS_$__TtC12AppsFlyerRPC18AppsFlyerRPCBridge`. If an RPC bump renames the class or module, the script fails; update the binding's `[Register]` / ApiDefinition name and `RPC_BRIDGE_SYMBOL` in the script together.
- **Optional SHA pins:** the script doesn't pin zip checksums. To add them, record `shasum -a 256` of each downloaded zip next to the version in the table above and compare in `refresh_ios` before unzipping.

## Asset notes

- `AppsFlyerLib.xcframework.zip` unpacks to a **static** XCFramework (`current ar archive`). Prefer this over `AppsFlyerLib-Dynamic.xcframework.zip`.
- RPC static zip: `AppsFlyerRPC-static.xcframework.zip` → `AppsFlyerRPC.xcframework`.
- Skip Strict / Dynamic assets for the shipping binding.
- `frameworks/_zips/` is gitignored.

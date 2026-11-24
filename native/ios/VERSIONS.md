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

## Asset notes

- `AppsFlyerLib.xcframework.zip` unpacks to a **static** XCFramework (`current ar archive`). Prefer this over `AppsFlyerLib-Dynamic.xcframework.zip`.
- RPC static zip: `AppsFlyerRPC-static.xcframework.zip` → `AppsFlyerRPC.xcframework`.
- Skip Strict / Dynamic assets for the shipping binding.
- `frameworks/_zips/` is gitignored.

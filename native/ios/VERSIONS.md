# iOS native XCFramework versions

Pinned for AppsFlyer.Maui iOS bindings (product path: static only).

| Component | Version | Release |
| --- | --- | --- |
| AppsFlyerLib | 7.0.4 | https://github.com/AppsFlyerSDK/AppsFlyerFramework/releases/tag/7.0.4 |
| AppsFlyerRPC | 7.0.41 | https://github.com/AppsFlyerSDK/appsflyer-apple-rpc/releases/tag/7.0.41 |

## Expected layout (after unpack)

```text
native/ios/frameworks/
  lib/AppsFlyerLib.xcframework
  rpc-static/AppsFlyerRPC.xcframework
```

Do not commit the XCFramework trees; they are large binaries. Populate locally or in CI (see README.md).

## Download (static assets)

```bash
mkdir -p native/ios/frameworks/_zips
cd native/ios/frameworks/_zips

gh release download 7.0.4 --repo AppsFlyerSDK/AppsFlyerFramework \
  --pattern "AppsFlyerLib.xcframework.zip"

gh release download 7.0.41 --repo AppsFlyerSDK/appsflyer-apple-rpc \
  --pattern "AppsFlyerRPC-static.xcframework.zip"
```

## Unpack

```bash
cd native/ios/frameworks
unzip -q _zips/AppsFlyerLib.xcframework.zip -d lib/
# Zip root is AppsFlyerLib.xcframework → lib/AppsFlyerLib.xcframework

unzip -q _zips/AppsFlyerRPC-static.xcframework.zip -d rpc-static/
# Zip root is AppsFlyerRPC.xcframework → rpc-static/AppsFlyerRPC.xcframework
```

## Asset notes

- `AppsFlyerLib.xcframework.zip` unpacks to a **static** XCFramework (`current ar archive`). Prefer this over `AppsFlyerLib-Dynamic.xcframework.zip`.
- RPC static zip: `AppsFlyerRPC-static.xcframework.zip` → `AppsFlyerRPC.xcframework`.
- Skip Strict / Dynamic assets for the shipping binding.

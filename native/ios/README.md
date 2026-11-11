# iOS native assets for AppsFlyer.Maui

Holds AppsFlyerLib + AppsFlyerRPC XCFrameworks consumed by `src/AppsFlyer.Maui.Bindings.iOS`.

## Layout

| Role | Path |
| --- | --- |
| Lib (static) | `frameworks/lib/AppsFlyerLib.xcframework` |
| RPC (static) | `frameworks/rpc-static/AppsFlyerRPC.xcframework` |

Versions and fetch steps: [VERSIONS.md](VERSIONS.md).

## Populate frameworks (local / CI)

Follow download + unpack in `VERSIONS.md` (GitHub releases: Lib **7.0.4**, RPC **7.0.41**).

XCFramework directories are not meant for git; keep only README placeholders and `VERSIONS.md` tracked. Product path is **static only** — do not place dynamic / Strict variants under `native/ios`.

## Binding project notes

- `NativeReference` Kind=`Static`, `SmartLink=False`, `ForceLoad=True`, `IsCxx=true`, `LinkerFlags=-ObjC`
- `SupportedOSPlatformVersion` **15.0** — AppsFlyerRPC creates a Swift `actor` on first `AppsFlyerRPCBridge.shared` access; min OS 15 uses the OS `libswift_Concurrency` instead of a weak back-deploy `@rpath` copy
- `NoBindingEmbedding=true` + `AppsFlyer.Maui.Bindings.iOS.targets` for consumer NativeReference sidecar (same idea as XamariniOSBinding)

## Headers (optional reference)

After unpack, ObjC bridge headers live inside the XCFrameworks, e.g.:

`frameworks/rpc-static/AppsFlyerRPC.xcframework/ios-arm64/AppsFlyerRPC.framework/Headers/AppsFlyerRPC-Swift.h`

---
id: F-064
name: iOS Binding and Static XCFrameworks
type: buildAndPackaging
platform: ios
status: active
last_verified: 2026-12-14
depends_on: []
---

## Business Purpose
Packages the static `AppsFlyerLib` and `AppsFlyerRPC` XCFrameworks and the binding for `AppsFlyerRPCBridge` into `AppsFlyer.Maui.Bindings.iOS`.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
At build / pack time; XCFrameworks are refreshed by the RC pipeline.

---

## Call Chain
```
src/AppsFlyer.Maui.Bindings.iOS/AppsFlyer.Maui.Bindings.iOS.csproj
  → NativeReference native/ios/frameworks/lib/AppsFlyerLib.xcframework (7.0.4)
                    native/ios/frameworks/rpc-static/AppsFlyerRPC.xcframework (7.0.41)
      ForceLoad, LinkerFlags "-ObjC -u _OBJC_CLASS_$__TtC12AppsFlyerRPC18AppsFlyerRPCBridge"
  → ApiDefinition.cs: [BaseType(Name = "_TtC12AppsFlyerRPC18AppsFlyerRPCBridge")] AppsFlyerRPCBridge
scripts/rc-prep-natives.sh RPC_BRIDGE_SYMBOL refreshes the frameworks and checks the same mangled symbol.
```

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui.Bindings.iOS/AppsFlyer.Maui.Bindings.iOS.csproj` | Binding project, native references, linker flags |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | Binding definition |
| `native/ios/VERSIONS.md` | Committed framework versions |
| `scripts/rc-prep-natives.sh` | Refreshes XCFrameworks in the RC pipeline |

---

## Input / Output
| | |
|--|--|
| **Input** | Committed XCFrameworks. |
| **Output** | `AppsFlyer.Maui.Bindings.iOS` NuGet. |

---

## Tests
No unit test (the binding needs an iOS build). Covered by `make smoke-ios`, `make e2e-ios` and RC `run-e2e-ios`.

---

## Known Limitations
- The Swift-mangled class name `_TtC12AppsFlyerRPC18AppsFlyerRPCBridge` is hard-coded in three places (ApiDefinition, linker flag, `rc-prep-natives.sh`); renaming the Swift module or class breaks the binding at runtime.
- iOS builds need a matching Xcode / iOS workload pair (`scripts/select-xcode26.sh`).

---

## Dependencies
```mermaid
flowchart LR
    F064["F-064 · iOS Binding and Static XCFrameworks"]:::buildAndPackaging
    classDef buildAndPackaging fill:#7048E8,color:#fff
```

No runtime feature dependency: this is build-time tooling or the base layer that other features depend on.

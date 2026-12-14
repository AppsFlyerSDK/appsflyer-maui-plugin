---
id: F-059
name: Invite Link Generation
type: deepLinking
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-058]
---

## Business Purpose
Generates a user-to-user invite OneLink for referral programs.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
After `SetAppInviteOneLink` and `Init`.

---

## Call Chain
```
AppsFlyerSdk.Default.GenerateInviteLink(options)
    [src/AppsFlyer.Maui/AppsFlyerSdk.cs: GenerateInviteLink]
  → RpcBridge.InvokeAsync("generateInviteLink", …)
      Android wire: generateInviteLink {awaitResponse, baseDeepLink←parameters/baseDeepLink, brandDomain←parameters/brandDomain, campaign←parameters/campaign, channel←parameters/channel, customerId←parameters/referrerCustomerId, referrerImageUrl←parameters/referrerImageUrl, referrerName←parameters/referrerName, userParams←parameters/userParams}
      iOS wire:     generateInviteLink {baseDeepLink←parameters/baseDeepLink, brandDomain←parameters/brandDomain, campaign←parameters/campaign, channel←parameters/channel, referrerCustomerId←parameters/referrerCustomerId, referrerImageUrl←parameters/referrerImageUrl, referrerName←parameters/referrerName, userParams←parameters/userParams}

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → Android: AndroidRpcTransport → AndroidRpcExecutor (serial) → AppsFlyerMauiShim.executeJson
             → AppsFlyerRpcHandler.execute    [src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java]
  → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
             [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

Related public API: `InviteLinkOptions` model.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/AppsFlyerSdk.cs` | `GenerateInviteLink` (public, hand-written) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `InviteLinkOptions { Channel, Campaign, ReferrerName, ReferrerImageUrl, CustomerId, BaseDeepLink, BrandDomain, UserParams }`; unset fields are omitted. |
| **Output** | `Task<string?>`: the generated link, or `null` when native returns no string. The facade always sends `awaitResponse: true`. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/FacadePayloadTests.cs` `GenerateInviteLink_all_fields`, `GenerateInviteLink_omits_unset_fields`, `Invalid_arguments_throw_and_send_nothing`. Used in `samples/AppsFlyerTestApp/CartPage.xaml.cs`.

---

## Known Limitations
- `CustomerId` is sent as `customerId` on Android and `referrerCustomerId` on iOS; `awaitResponse` is dropped by the iOS mapping. Both come from the schema.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F059["F-059 · Invite Link Generation"]:::deepLinking
    F058["F-058 · App Invite OneLink Template"]:::deepLinking
    F059 -->|"depends on"| F058
    classDef deepLinking fill:#E64980,color:#fff
```

---
id: F-045
name: Validate and Log In-App Purchase
type: purchaseValidation
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Validates a store purchase with AppsFlyer and logs it as a revenue event only if it is valid, preventing fraudulent revenue.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
After a completed store purchase (Google Play Billing or StoreKit).

---

## Call Chain
```
AppsFlyerSdk.Default.ValidateAndLogInAppPurchase(purchase, additionalParameters?)
    [src/AppsFlyer.Maui/AppsFlyerSdk.cs: ValidateAndLogInAppPurchase]
  → RpcBridge.InvokeAsync("validateAndLogInAppPurchase", …)
      Android wire: validateAndLogInAppPurchase {additionalParameters, productId←purchase/productId, purchaseToken←purchase/purchaseToken, purchaseType←purchase/purchaseType (transform androidPurchaseType)}
      iOS wire:     validateAndLogInAppPurchase {additionalParameters, product/productId←purchase/productId, transaction/purchaseType←purchase/purchaseType (transform iosPurchaseType), transaction/transactionId←purchase/transactionId}

RpcBridge.InvokeAsync → RpcMap.ForPlatform + RpcResolver.ApplyMappings → RpcBridge.SendAsync (60 s timeout)
    [src/AppsFlyer.Maui/Rpc/RpcBridge.cs, src/AppsFlyer.Maui/Rpc/RpcProtocol.cs, src/AppsFlyer.Maui/Generated/RpcMap.g.cs]
  → Android: AndroidRpcTransport → AndroidRpcExecutor (serial) → AppsFlyerMauiShim.executeJson
             → AppsFlyerRpcHandler.execute    [src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java]
  → iOS: IosRpcTransport → RpcCallbackTask.Run → AppsFlyerRPCBridge.Shared.ExecuteJson
             [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs, src/AppsFlyer.Maui/Rpc/RpcTransport.cs, src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

Related public API: `PurchaseDetails` model.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/AppsFlyerSdk.cs` | `ValidateAndLogInAppPurchase` (public, hand-written) |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync` / `SendAsync`: mapping, timeout, envelope parsing |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Per-platform wire names and parameter mappings |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Android: forwards to `AppsFlyerRpcHandler` (af-android-plugin-bridge) |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | iOS: binding of `AppsFlyerRPCBridge` (AppsFlyerRPC) |
| `schema/appsflyer-plugins-rpc-schema.json` | Canonical method, parameters and per-platform mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | `PurchaseDetails { ProductId (required), PurchaseType (required: "subscription" or "one_time_purchase" / "oneTimePurchase"), PurchaseToken (Android), TransactionId (iOS) }`, optional `additionalParameters`. |
| **Output** | `Task<JsonElement>`: the native result data, or `default(JsonElement)` (`ValueKind.Undefined`) when native returned no data. Faults like any RPC (F-015). |

---

## Tests
`tests/AppsFlyer.Maui.Tests/FacadePayloadTests.cs` `ValidateAndLogInAppPurchase_flattens_per_platform`, `ValidateAndLogInAppPurchase_returns_default_when_data_absent`, `Invalid_arguments_throw_and_send_nothing`; `tests/AppsFlyer.Maui.Tests/RpcResolverTests.cs` `AndroidPurchaseType_transform`. No native or store test.

---

## Known Limitations
- The request is reshaped per platform: flat `{productId, purchaseToken, purchaseType}` on Android, nested `{product: {productId}, transaction: {purchaseType, transactionId}}` on iOS. `PurchaseToken` is dropped on iOS and `TransactionId` on Android.
- The result is an untyped `JsonElement`; its shape is defined by native.
- On targets without a native transport (`net10.0`, Windows, Mac Catalyst) the call throws `PlatformNotSupportedException`.

---

## Dependencies
```mermaid
flowchart LR
    F045["F-045 · Validate and Log In-App Purchase"]:::purchaseValidation
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F045 -->|"depends on"| F003
    classDef purchaseValidation fill:#F59F00,color:#fff
    classDef sdkCore fill:#4C6EF5,color:#fff
```

---
id: F-015
name: Error Model (AppsFlyerException)
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Gives apps one exception type to catch for native failures, with a `Kind` separating protocol / transport problems from SDK-reported failures.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Thrown from any awaited facade when the native envelope reports a failure.

---

## Call Chain
```
RpcBridge.SendAsync → ThrowIfFailed(method, envelope)              [src/AppsFlyer.Maui/Rpc/RpcBridge.cs: ThrowIfFailed]
  envelope.error                → AppsFlyerException(Protocol, error.code, message)
  envelope.result.success false → AppsFlyerException(Sdk, TryGetSdkCode, message ?? TryGetSdkMessage ?? fallback)
  malformed / empty JSON        → AppsFlyerException(Protocol, null, "...empty or malformed response.")
Android side: RpcEnvelope.from → protocolError (400/404/422/500/503) | sdkError | success   [native/android/shim/src/main/java/com/appsflyer/maui/RpcEnvelope.java]
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

Related public API: `AppsFlyerException` (`Kind`, `Code`); `AppsFlyerExceptionKind` (`Protocol`, `Sdk`).

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Models.cs` | `AppsFlyerException`, `AppsFlyerExceptionKind` |
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `ThrowIfFailed`, `TryGetSdkCode`, `TryGetSdkMessage` |
| `native/android/shim/src/main/java/com/appsflyer/maui/RpcEnvelope.java` | Android envelope shapes |
| `tests/contract/android-sdk-error.json` | Shared Android SDK-error fixture |

---

## Input / Output
| | |
|--|--|
| **Input** | Native response envelope. |
| **Output** | `AppsFlyerException`. Other failures stay distinct: `TimeoutException`, `OperationCanceledException`, `PlatformNotSupportedException`, `ArgumentException` / `ArgumentNullException` from facade guards, `InvalidOperationException` from `Init`. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcBridgeTests.cs`: `Protocol_error_throws_AppsFlyerException`, `Sdk_failure_throws_AppsFlyerException`, `Android_sdk_error_fixture_maps_to_AppsFlyerException`, `Ios_flat_errorCode_maps_to_AppsFlyerException`, `Ios_flat_string_errorCode_maps_to_AppsFlyerException`, `Sdk_failure_without_int_code_maps_message_and_null_code`, `Sdk_failure_with_error_code_and_no_message_uses_fallback_message`, `Unparseable_response_throws_protocol_AppsFlyerException`. `tests/android-shim/.../RpcEnvelopeTest.java`.

---

## Known Limitations
- `Code` is `null` when native sends a non-integer code; the native message is kept.

---

## Dependencies
```mermaid
flowchart LR
    F015["F-015 · Error Model (AppsFlyerException)"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F015 -->|"depends on"| F003
    classDef sdkCore fill:#4C6EF5,color:#fff
```

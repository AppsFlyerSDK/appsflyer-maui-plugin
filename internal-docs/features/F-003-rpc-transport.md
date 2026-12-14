---
id: F-003
name: C# to Native JSON-RPC Transport
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: []
---

## Business Purpose
Every public API is a JSON-RPC request to the SDK 7 native bridges. This transport builds the request, applies per-platform wire names and parameter mappings, enforces the timeout, and turns the response envelope into a result or an exception. Every other runtime feature depends on it.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
On every facade call.

---

## Call Chain
```
AppsFlyerSdk facade (generated or hand-written)
  → RpcBridge.InvokeAsync(schemaName, params, ct)                 [src/AppsFlyer.Maui/Rpc/RpcBridge.cs: InvokeAsync]
    → RpcMap.ForPlatform(schemaName, CurrentPlatform)             [src/AppsFlyer.Maui/Generated/RpcMap.g.cs: ForPlatform]
    → RpcResolver.ApplyMappings(params, mappings)                 [src/AppsFlyer.Maui/Rpc/RpcProtocol.cs: ApplyMappings, ApplyValueMapOrTransform, SetByPointer]
  → RpcBridge.SendAsync(method, wireName, params, ct)             [src/AppsFlyer.Maui/Rpc/RpcBridge.cs: SendAsync]
      wireName null → PlatformNotSupportedException; no transport (net10.0 / Windows / Mac Catalyst) → PlatformNotSupportedException
      serialize RpcRequest {id: "maui-N", method: wire, params}   [src/AppsFlyer.Maui/Rpc/RpcProtocol.cs: RpcRequest, RpcJsonContext]
      linked CTS with 60 s CancelAfter
    → Android: AndroidRpcTransport.ExecuteAsync                    [src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs]
        → AndroidRpcExecutor.ExecuteAsync (SemaphoreSlim(1,1), one call at a time)  [src/AppsFlyer.Maui/Rpc/RpcTransport.cs: AndroidRpcExecutor]
        → Task.Run(AppsFlyerMauiShim.executeJson)                  [native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java: executeJson, ensureHandler]
          → AppsFlyerRpcHandler.execute (af-android-plugin-bridge 7.0.13, closed source)
          → RpcEnvelope.from(response)                              [native/android/shim/src/main/java/com/appsflyer/maui/RpcEnvelope.java: from, success, protocolError, sdkError]
    → iOS: IosRpcTransport.ExecuteAsync                            [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs]
        → RpcCallbackTask.Run                                      [src/AppsFlyer.Maui/Rpc/RpcTransport.cs: RpcCallbackTask.Run]
        → AppsFlyerRPCBridge.Shared.ExecuteJson(json, completion)  [src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs] (AppsFlyerRPC.xcframework, closed source)
  → JsonSerializer.Deserialize<RpcEnvelope>                       (malformed → AppsFlyerException(Protocol, null))
  → ThrowIfFailed: error → AppsFlyerException(Protocol, code); result.success == false → AppsFlyerException(Sdk, code)
  → log "RPC {Method} requestId errorCode durationMs" (never parameter values)
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `InvokeAsync`, `SendAsync`, `ThrowIfFailed`, `TryGetSdkCode`, `TryGetSdkMessage`, `ReadString`, `ReadBool` |
| `src/AppsFlyer.Maui/Rpc/RpcProtocol.cs` | `RpcEnvelope`, `RpcResult`, `RpcProtocolError`, `RpcRequest`, `RpcResolver` |
| `src/AppsFlyer.Maui/Rpc/RpcJson.cs` | `RpcJson.Object` / `Node`: culture-invariant JSON building, null properties skipped |
| `src/AppsFlyer.Maui/Rpc/RpcTransport.cs` | `IRpcTransport`, `RpcCallbackTask`, `AndroidRpcExecutor` |
| `src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs` | Android transport; context provider `Platform.CurrentActivity ?? Application.Context`; event listener |
| `src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs` | iOS transport; `SetEventHandler` |
| `native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java` | Java shim over `AppsFlyerRpcHandler` |
| `native/android/shim/src/main/java/com/appsflyer/maui/RpcEnvelope.java` | Builds the iOS-shaped envelope on Android; codes 400/404/422/500/503 are protocol errors |
| `src/AppsFlyer.Maui.Bindings.iOS/ApiDefinition.cs` | Binding of `AppsFlyerRPCBridge` (`shared`, `executeJson:completion:`, `setEventHandler:`) |
| `src/AppsFlyer.Maui/Generated/RpcMap.g.cs` | Generated wire names and mappings |

---

## Input / Output
| | |
|--|--|
| **Input** | Schema method name and a `JsonObject` in the schema's `publicApi` shape. |
| **Output** | `RpcEnvelope` on success. `AppsFlyerException` with `Kind` `Protocol` (envelope `error`, or empty / malformed response) or `Sdk` (`result.success == false`) and the native `Code` when it is an int. `TimeoutException` after 60 s and `OperationCanceledException` on caller cancellation; in both cases native work may still run, and on Android the executor keeps the gate until native returns. An envelope with neither `result` nor `error`, or a `result` without `success`, is treated as success. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/RpcBridgeTests.cs` (all), `tests/AppsFlyer.Maui.Tests/RpcResolverTests.cs` (mappings, value maps, transforms, deep pointers), `tests/AppsFlyer.Maui.Tests/AndroidRpcExecutorTests.cs` (serial order, cancellation while queued or running), `tests/AppsFlyer.Maui.Tests/RpcCallbackTaskTests.cs` (late callback dropped, null response), `tests/AppsFlyer.Maui.Tests/LocaleSafeJsonNumberTests.cs` (invariant decimals under comma cultures, non-finite doubles to 0), `tests/android-shim/src/test/java/com/appsflyer/maui/RpcEnvelopeTest.java` and `AppsFlyerMauiShimTest.java` (envelope shapes against `tests/contract/android-sdk-error.json`, missing context provider, malformed request). No test drives a real native bridge; E2E covers it end to end.

---

## Known Limitations
- Android calls are strictly serial: a slow native call (for example `Start(awaitResponse: true)`) delays every later call, including ones from other threads.
- After a timeout or cancellation the outcome is unknown: the native call may still take effect.
- `RpcBridge.ReadBool` returns `false` for missing or non-boolean data, so a malformed native answer to `IsStopped` / `IsSessionReady` / `IsPreInstalledApp` is indistinguishable from `false`.
- Unsupported targets (`net10.0` without a platform, Windows, Mac Catalyst) construct normally but every call throws `PlatformNotSupportedException`.
- Everything past `AppsFlyerRpcHandler.execute` and `AppsFlyerRPCBridge.executeJson` is closed source; wire-to-native mapping comes from `schema/appsflyer-plugins-rpc-schema.json`.

---

## Dependencies
```mermaid
flowchart LR
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    classDef sdkCore fill:#4C6EF5,color:#fff
```

No runtime feature dependency: this is build-time tooling or the base layer that other features depend on.

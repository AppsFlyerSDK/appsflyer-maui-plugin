---
id: F-004
name: Native-to-C# Event Routing and Replay
type: sdkCore
platform: both
status: active
last_verified: 2026-12-14
depends_on: [F-003]
---

## Business Purpose
Delivers native callbacks (conversion data, deep links, session ready) to C# events. The one-shot replay means an app that subscribes slightly after native fires still receives the payload, which matters for install conversion data and cold-start deep links.

> TODO: enrich from product specs — provide a Notion database URL and re-run Phase 4 of `.claude/prompts/generate-feature-catalog.md` to fill this automatically.

---

## Trigger
Whenever the native bridge emits an event, on the native callback thread. Native only emits after the matching `Register*Listener` RPC.

---

## Call Chain
```
Android: AppsFlyerMauiShim.setEventListener → AndroidRpcTransport.EventListener.OnEvent   [native/android/shim/src/main/java/com/appsflyer/maui/AppsFlyerMauiShim.java, src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs]
iOS:     AppsFlyerRPCBridge.Shared.SetEventHandler(json => EventReceived)              [src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs]
  → IRpcTransport.EventReceived → RpcBridge.HandleNativeEventJson(json)               [src/AppsFlyer.Maui/Rpc/RpcBridge.cs: HandleNativeEventJson]
      "onConversionDataSuccess"                 → ConversionDataSuccess(ConversionDataEventArgs(RpcJson.ToDictionary(data)))
      "onConversionDataFail"                    → ConversionDataFail(ParseConversionFail(data))
      "onDeepLinking" (Android) / "onDeepLinkReceived" (iOS) → DeepLinkReceived(DeepLink.ParseEventData(data))  [src/AppsFlyer.Maui/Models.cs]
      "onSessionReady"                          → SessionReady(SessionReadyEventArgs)
      other / malformed                         → LogWarning (no payload), dropped
  → AppsFlyerSdk ctor wires each action to ReplayEvent<T>.HandlerOrBuffer → Raise   [src/AppsFlyer.Maui/AppsFlyerSdk.cs: ReplayEvent, Raise]
      no subscriber yet → keep the last payload; first subscriber gets it once (Add)
      handler exception → LogError, later handlers still run
```

The chain ends at the native RPC entry points: `AppsFlyerRpcHandler.execute` (`com.appsflyer:af-android-plugin-bridge`, a Maven dependency) on Android and `AppsFlyerRPCBridge.executeJson` (`AppsFlyerRPC.xcframework`, committed as a binary) on iOS. Neither is source in this repository, so the mapping from the wire method to the native `AppsFlyerLib` call is taken from `schema/appsflyer-plugins-rpc-schema.json`, not from source.

---

## Files
| File | Role |
|------|------|
| `src/AppsFlyer.Maui/Rpc/RpcBridge.cs` | `HandleNativeEventJson`, `ParseConversionFail` |
| `src/AppsFlyer.Maui/AppsFlyerSdk.cs` | Public events, `ReplayEvent<T>`, `Raise` |
| `src/AppsFlyer.Maui/Models.cs` | Event args types, `DeepLink.ParseEventData` |
| `src/AppsFlyer.Maui/Platforms/Android/AndroidRpcTransport.cs` | Android event listener |
| `src/AppsFlyer.Maui/Platforms/iOS/IosRpcTransport.cs` | iOS event handler |

---

## Input / Output
| | |
|--|--|
| **Input** | Native event JSON `{event, data}`. |
| **Output** | C# `EventHandler<T>` invocations on the native callback thread (not the UI thread). Unknown, malformed or throwing events are logged by type only and dropped; nothing escapes to native. |

---

## Tests
`tests/AppsFlyer.Maui.Tests/EventPipelineTests.cs` (all: name mapping, replay once, independent replay per event type, throwing handlers, malformed / unknown events, payload never logged), `tests/AppsFlyer.Maui.Tests/DeepLinkParsingTests.cs`.

---

## Known Limitations
- Event names are hard-coded in `HandleNativeEventJson`; a new native event needs a code change (the generated `RpcMap` no longer carries callback mappings).
- Only the last missed payload per event type is kept; earlier ones are lost.
- Handlers run on the native callback thread. UI work must be marshalled by the app (`MainThread.BeginInvokeOnMainThread`).
- Bug candidate: `ParseConversionFail` calls `TryGetInt32` on `code` without checking `ValueKind`. A string or null `code` throws `InvalidOperationException`, the generic catch logs a warning and the whole `ConversionDataFailed` event is dropped. No test covers it.

---

## Dependencies
```mermaid
flowchart LR
    F004["F-004 · Native-to-C# Event Routing and Replay"]:::sdkCore
    F003["F-003 · C# to Native JSON-RPC Transport"]:::sdkCore
    F004 -->|"depends on"| F003
    classDef sdkCore fill:#4C6EF5,color:#fff
```

# Android native shim (MAUI)

Java facade over `AppsFlyerRpcHandler` that emits the iOS-shaped JSON envelope
`{result, error}` for the C# transport.

To update dependencies, build, or test, follow [docs/UPDATING.md](../../docs/UPDATING.md).

## Layout

- `shim/`: Android library module built by `@(AndroidGradleProject)` from
  `AppsFlyer.Maui.Bindings.Android`
- Entry type: `com.appsflyer.maui.AppsFlyerMauiShim`
  - `executeJson(request, callback)`
  - `setEventListener(listener)`
  - `setContextProvider(provider)`

#if ANDROID
using AppsFlyer.Maui.Bindings.Android;
using AppsFlyer.Maui.Internal;
using Android.Content;
using Object = Java.Lang.Object;

namespace AppsFlyer.Maui.Platforms.Android;

internal sealed class AndroidRpcTransport : IRpcTransport
{
    private readonly AppsFlyerMauiShim _shim = new();
    private readonly AndroidRpcExecutor _executor = new();

    public AndroidRpcTransport()
    {
        _shim.SetContextProvider(new ApplicationContextProvider());
        _shim.SetEventListener(new Callback(json => EventReceived?.Invoke(json)));
    }

    public event Action<string>? EventReceived;

    public Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default) =>
        _executor.ExecuteAsync(
            requestJson,
            (json, ct) => RpcCallbackTask.Run(
                json,
                (request, onResponse) => _shim.ExecuteJson(request, new Callback(onResponse)),
                ct),
            cancellationToken);

    private sealed class ApplicationContextProvider : Object, AppsFlyerMauiShim.IContextProvider
    {
        public Context? Context => global::Android.App.Application.Context;
    }

    private sealed class Callback(Action<string> onJson)
        : Object, AppsFlyerMauiShim.IJsonCallback, AppsFlyerMauiShim.IEventListener
    {
        public void OnResult(string? jsonEnvelope) => onJson(jsonEnvelope ?? string.Empty);

        public void OnEvent(string? eventJson) => onJson(eventJson ?? string.Empty);
    }
}
#endif

#if ANDROID
using Android.Content;
using AppsFlyer.Maui.Bindings.Android;
using AppsFlyer.Maui.Internal;
using Microsoft.Maui.ApplicationModel;
using Object = Java.Lang.Object;

namespace AppsFlyer.Maui.Platforms.Android;

internal sealed class AndroidRpcTransport : IRpcTransport
{
    private readonly AppsFlyerMauiShim _shim = new();
    private readonly AndroidRpcExecutor _executor = new();
    private readonly ApplicationContextProvider _contextProvider = new();
    private readonly Callback _eventListener;

    public AndroidRpcTransport()
    {
        _eventListener = new Callback(json => EventReceived?.Invoke(json));
        _shim.SetContextProvider(_contextProvider);
        _shim.SetEventListener(_eventListener);
    }

    public event Action<string>? EventReceived;

    public Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(requestJson);

        // al: native calls can't be cancelled; the executor returns on cancel but holds its gate until native finishes
        return _executor.ExecuteAsync(
            requestJson,
            (json, _) => Task.Run(() => InvokeShim(json), CancellationToken.None),
            cancellationToken);
    }

    private string InvokeShim(string request)
    {
        var result = string.Empty;
        using var callback = new Callback(r => result = r);
        _shim.ExecuteJson(request, callback);
        return result;
    }

    private sealed class ApplicationContextProvider : Object, AppsFlyerMauiShim.IContextProvider
    {
        public Context? Context => Platform.CurrentActivity ?? global::Android.App.Application.Context;
    }

    private sealed class Callback(Action<string> onJson)
        : Object, AppsFlyerMauiShim.IJsonCallback, AppsFlyerMauiShim.IEventListener
    {
        public void OnResult(string? jsonEnvelope) => onJson(jsonEnvelope ?? string.Empty);

        public void OnEvent(string? eventJson) => onJson(eventJson ?? string.Empty);
    }
}
#endif

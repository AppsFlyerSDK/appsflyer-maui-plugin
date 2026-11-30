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
    private readonly EventListener _eventListener;

    public AndroidRpcTransport()
    {
        _eventListener = new EventListener(json => EventReceived?.Invoke(json));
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
            (json, _) => Task.Run(() => _shim.ExecuteJson(json) ?? string.Empty, CancellationToken.None),
            cancellationToken);
    }

    private sealed class ApplicationContextProvider : Object, AppsFlyerMauiShim.IContextProvider
    {
        public Context? Context => Platform.CurrentActivity ?? global::Android.App.Application.Context;
    }

    private sealed class EventListener(Action<string> onEvent) : Object, AppsFlyerMauiShim.IEventListener
    {
        public void OnEvent(string? eventJson) => onEvent(eventJson ?? string.Empty);
    }
}
#endif

#if ANDROID
using AppsFlyer.Maui.Bindings.Android;
using Android.App;
using Android.Content;
using Object = Java.Lang.Object;

namespace AppsFlyer.Maui.Platforms.Android;

internal sealed class MauiShimAndroidRpcBridge
{
    private readonly AppsFlyerMauiShim _shim = new();

    public MauiShimAndroidRpcBridge()
    {
        _shim.SetContextProvider(new ApplicationContextProvider());
    }

    public void ExecuteJson(string requestJson, Action<string> onResponse)
    {
        _shim.ExecuteJson(requestJson, new JsonCallback(onResponse));
    }

    public void SetEventListener(Action<string>? onEvent)
    {
        _shim.SetEventListener(onEvent is null ? null : new EventListener(onEvent));
    }

    private sealed class ApplicationContextProvider : Object, AppsFlyerMauiShim.IContextProvider
    {
        public Context? Context => global::Android.App.Application.Context;
    }

    private sealed class JsonCallback : Object, AppsFlyerMauiShim.IJsonCallback
    {
        private readonly Action<string> _onResponse;

        public JsonCallback(Action<string> onResponse) => _onResponse = onResponse;

        public void OnResult(string? jsonEnvelope) => _onResponse(jsonEnvelope ?? string.Empty);
    }

    private sealed class EventListener : Object, AppsFlyerMauiShim.IEventListener
    {
        private readonly Action<string> _onEvent;

        public EventListener(Action<string> onEvent) => _onEvent = onEvent;

        public void OnEvent(string? eventJson) => _onEvent(eventJson ?? string.Empty);
    }
}
#endif

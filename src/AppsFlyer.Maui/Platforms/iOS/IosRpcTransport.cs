#if IOS
using AppsFlyer.Maui.Bindings.iOS;
using AppsFlyer.Maui.Core;

namespace AppsFlyer.Maui.Platforms.iOS;

internal sealed class IosRpcTransport : IRpcTransport
{
    private readonly object _gate = new();
    private Action<string>? _eventHandler;

    public event Action<string>? EventReceived
    {
        add
        {
            lock (_gate)
            {
                var wasEmpty = _eventHandler is null;
                _eventHandler += value;
                if (wasEmpty)
                    AppsFlyerRPCBridge.Shared.SetEventHandler(OnNativeEvent);
            }
        }
        remove
        {
            lock (_gate)
            {
                _eventHandler -= value;
                if (_eventHandler is null)
                    AppsFlyerRPCBridge.Shared.RemoveEventHandler();
            }
        }
    }

    public Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default) =>
        RpcCallbackTask.Run(requestJson, AppsFlyerRPCBridge.Shared.ExecuteJson, cancellationToken);

    private void OnNativeEvent(string json)
    {
        Action<string>? handler;
        lock (_gate)
            handler = _eventHandler;
        handler?.Invoke(json);
    }
}
#endif

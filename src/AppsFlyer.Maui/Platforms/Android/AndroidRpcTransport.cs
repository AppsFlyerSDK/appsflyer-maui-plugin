#if ANDROID
using AppsFlyer.Maui.Core;

namespace AppsFlyer.Maui.Platforms.Android;

internal sealed class AndroidRpcTransport : IRpcTransport
{
    private readonly MauiShimAndroidRpcBridge _bridge = new();
    private readonly Core.AndroidRpcExecutor _executor = new();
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
                    _bridge.SetEventListener(OnNativeEvent);
            }
        }
        remove
        {
            lock (_gate)
            {
                _eventHandler -= value;
                if (_eventHandler is null)
                    _bridge.SetEventListener(null);
            }
        }
    }

    public Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default) =>
        _executor.ExecuteAsync(
            requestJson,
            (json, ct) => RpcCallbackTask.Run(json, _bridge.ExecuteJson, ct),
            cancellationToken);

    private void OnNativeEvent(string json)
    {
        Action<string>? handler;
        lock (_gate)
            handler = _eventHandler;
        handler?.Invoke(json);
    }
}
#endif

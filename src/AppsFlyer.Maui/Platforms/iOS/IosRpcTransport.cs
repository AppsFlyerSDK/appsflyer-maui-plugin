#if IOS
using AppsFlyer.Maui.Bindings.iOS;
using AppsFlyer.Maui.Internal;

namespace AppsFlyer.Maui.Platforms.iOS;

internal sealed class IosRpcTransport : IRpcTransport
{
    public IosRpcTransport() => AppsFlyerRPCBridge.Shared.SetEventHandler(json => EventReceived?.Invoke(json));

    public event Action<string>? EventReceived;

    public Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default) =>
        RpcCallbackTask.Run(requestJson, AppsFlyerRPCBridge.Shared.ExecuteJson, cancellationToken);
}
#endif

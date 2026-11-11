namespace AppsFlyer.Maui.Core;

internal static class RpcTransportFactory
{
    // al: unit-test seam for InitAsync / facade RPC without native bridges
    internal static IRpcTransport? Override { get; set; }

    public static IRpcTransport Create()
    {
        if (Override is not null)
            return Override;

#if ANDROID
        return new Platforms.Android.AndroidRpcTransport();
#elif IOS
        return new Platforms.iOS.IosRpcTransport();
#else
        return new UnsupportedRpcTransport();
#endif
    }
}

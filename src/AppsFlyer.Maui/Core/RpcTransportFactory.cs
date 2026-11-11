namespace AppsFlyer.Maui.Core;

internal static class RpcTransportFactory
{
    public static IRpcTransport Create()
    {
#if ANDROID
        return new Platforms.Android.AndroidRpcTransport();
#elif IOS
        return new Platforms.iOS.IosRpcTransport();
#else
        return new UnsupportedRpcTransport();
#endif
    }
}

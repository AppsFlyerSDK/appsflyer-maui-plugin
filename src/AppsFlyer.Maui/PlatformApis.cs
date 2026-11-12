using System.Runtime.Versioning;
using AppsFlyer.Maui.Internal;

namespace AppsFlyer.Maui;

/// <summary>Android-only AppsFlyer APIs.</summary>
[SupportedOSPlatform("android")]
public sealed partial class AndroidApi
{
    private readonly RpcBridge _bridge;

    internal AndroidApi(RpcBridge bridge) => _bridge = bridge;
}

/// <summary>iOS-only AppsFlyer APIs.</summary>
[SupportedOSPlatform("ios")]
public sealed partial class IosApi
{
    private readonly RpcBridge _bridge;

    internal IosApi(RpcBridge bridge) => _bridge = bridge;
}

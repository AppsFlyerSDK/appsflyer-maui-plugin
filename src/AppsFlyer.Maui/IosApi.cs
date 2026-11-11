using System.Runtime.Versioning;
using AppsFlyer.Maui.Internal;

namespace AppsFlyer.Maui;

/// <summary>iOS-only AppsFlyer APIs (14 schema methods; some internal / not exposed).</summary>
[SupportedOSPlatform("ios")]
public sealed partial class IosApi
{
    private readonly RpcBridge _bridge;

    internal IosApi(RpcBridge bridge) => _bridge = bridge;

    private static void EnsureIos()
    {
        if (!OperatingSystem.IsIOS())
            throw new PlatformNotSupportedException("This AppsFlyer API is iOS-only.");
    }
}

using System.Runtime.Versioning;
using AppsFlyer.Maui.Internal;

namespace AppsFlyer.Maui;

/// <summary>Android-only AppsFlyer APIs (20 schema methods; some internal / not exposed).</summary>
[SupportedOSPlatform("android")]
public sealed partial class AndroidApi
{
    private readonly RpcBridge _bridge;

    internal AndroidApi(RpcBridge bridge) => _bridge = bridge;

    private static void EnsureAndroid()
    {
        if (!OperatingSystem.IsAndroid())
            throw new PlatformNotSupportedException("This AppsFlyer API is Android-only.");
    }
}

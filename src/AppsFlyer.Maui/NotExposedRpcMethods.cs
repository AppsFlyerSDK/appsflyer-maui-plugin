namespace AppsFlyer.Maui;

/// <summary>
/// Schema methods with no public or internal facade. Coverage tests treat these as intentional gaps.
/// </summary>
public static class NotExposedRpcMethods
{
    public static readonly IReadOnlyList<string> All =
    [
        "handleOpenURL",
        "onPause",
        "unregisterConversionListener",
        "unregisterDeepLinkListener",
        "unregisterSessionReadyListener",
    ];
}

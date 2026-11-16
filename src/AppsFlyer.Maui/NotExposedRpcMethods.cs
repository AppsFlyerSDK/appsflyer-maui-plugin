namespace AppsFlyer.Maui;

/// <summary>
/// Schema methods with no public or internal facade. Coverage tests treat these as intentional gaps.
/// </summary>
internal static class NotExposedRpcMethods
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

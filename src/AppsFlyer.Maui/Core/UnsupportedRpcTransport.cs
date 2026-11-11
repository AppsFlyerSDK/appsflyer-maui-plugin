namespace AppsFlyer.Maui.Core;

/// <summary>
/// net10.0 / Windows / Mac Catalyst: AppsFlyer.Maui is Android and iOS only.
/// </summary>
internal sealed class UnsupportedRpcTransport : IRpcTransport
{
    private static readonly PlatformNotSupportedException NotSupported = new(
        "AppsFlyer.Maui supports Android and iOS only. Windows and Mac Catalyst are not supported.");

    public event Action<string>? EventReceived
    {
        add { }
        remove { }
    }

    public Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default)
    {
        _ = requestJson;
        _ = cancellationToken;
        return Task.FromException<string>(NotSupported);
    }
}

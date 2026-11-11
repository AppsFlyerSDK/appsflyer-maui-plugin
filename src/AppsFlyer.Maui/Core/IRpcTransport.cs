namespace AppsFlyer.Maui.Core;

/// <summary>
/// Platform RPC bridge seam: send a JSON request and receive response / event JSON.
/// </summary>
internal interface IRpcTransport
{
    /// <summary>
    /// Sends a wire JSON request and returns the raw response envelope JSON.
    /// </summary>
    Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default);

    /// <summary>
    /// Raised when the native bridge pushes an event JSON payload.
    /// </summary>
    event Action<string>? EventReceived;
}

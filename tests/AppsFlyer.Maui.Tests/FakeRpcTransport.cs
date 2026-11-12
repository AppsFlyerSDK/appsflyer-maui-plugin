using System.Text.Json;
using AppsFlyer.Maui.Internal;

namespace AppsFlyer.Maui.Tests;

/// <summary>Records requests and returns scripted responses / events; unscripted calls echo a success.</summary>
internal sealed class FakeRpcTransport : IRpcTransport
{
    private readonly Queue<Func<string, CancellationToken, Task<string>>> _scripted = new();

    public List<string> Requests { get; } = new();

    public Func<string, CancellationToken, Task<string>>? DefaultHandler { get; set; }

    public event Action<string>? EventReceived;

    public void EnqueueResponse(string responseJson) =>
        _scripted.Enqueue((_, _) => Task.FromResult(responseJson));

    public void RaiseEvent(string eventJson) => EventReceived?.Invoke(eventJson);

    public Task<string> ExecuteAsync(string requestJson, CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled<string>(cancellationToken);

        Requests.Add(requestJson);

        if (_scripted.Count > 0)
            return _scripted.Dequeue()(requestJson, cancellationToken);

        if (DefaultHandler is not null)
            return DefaultHandler(requestJson, cancellationToken);

        return EchoSuccess(requestJson);
    }

    /// <summary>Success envelope carrying the request's id and, when given, <paramref name="dataJson"/> as <c>data</c>.</summary>
    public static Task<string> EchoSuccess(string requestJson, string? dataJson = null)
    {
        using var doc = JsonDocument.Parse(requestJson);
        var id = doc.RootElement.GetProperty("id").GetString();
        var data = dataJson is null ? "" : $@",""data"":{dataJson}";
        return Task.FromResult($@"{{""id"":""{id}"",""result"":{{""success"":true{data}}}}}");
    }
}

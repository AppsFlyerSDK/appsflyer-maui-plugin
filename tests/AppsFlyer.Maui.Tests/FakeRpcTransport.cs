using AppsFlyer.Maui.Core;

namespace AppsFlyer.Maui.Tests;

/// <summary>Records requests and returns scripted responses / events.</summary>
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
        Requests.Add(requestJson);

        if (_scripted.Count > 0)
            return _scripted.Dequeue()(requestJson, cancellationToken);

        if (DefaultHandler is not null)
            return DefaultHandler(requestJson, cancellationToken);

        return Task.FromResult("""{"id":"maui-0","result":{"success":true}}""");
    }
}

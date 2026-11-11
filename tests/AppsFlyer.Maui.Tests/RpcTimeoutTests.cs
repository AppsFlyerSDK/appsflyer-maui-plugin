using AppsFlyer.Maui.Core;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class RpcTimeoutTests
{
    [Fact]
    public async Task Hanging_transport_throws_TimeoutException()
    {
        var transport = new FakeRpcTransport
        {
            DefaultHandler = async (_, ct) =>
            {
                await Task.Delay(Timeout.Infinite, ct);
                return "{}";
            },
        };

        // Inject short timeout; production DefaultTimeout remains 60s.
        var client = new RpcClient(transport, TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAsync<TimeoutException>(() => client.SendAsync("start", "start"));
    }
}

using AppsFlyer.Maui.Core;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class AndroidCallOrderTests
{
    [Fact]
    public async Task ExecuteAsync_preserves_serial_completion_order()
    {
        var executor = new AndroidRpcExecutor();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var order = new List<string>();
        var lockObj = new object();

        async Task<string> Invoke(string json, CancellationToken ct)
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var method = doc.RootElement.GetProperty("method").GetString()!;
            if (method == "slow")
                await gate.Task.WaitAsync(ct);
            else
                await Task.Delay(20, ct);

            lock (lockObj)
                order.Add(method);
            return """{"id":"x","result":{"success":true}}""";
        }

        var slow = executor.ExecuteAsync("""{"id":"1","method":"slow","params":{}}""", Invoke, CancellationToken.None);
        var fast = executor.ExecuteAsync("""{"id":"2","method":"fast","params":{}}""", Invoke, CancellationToken.None);

        await Task.Delay(50);
        gate.SetResult();

        await Task.WhenAll(slow, fast);
        Assert.Equal(["slow", "fast"], order);
    }
}

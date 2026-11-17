using System.Reflection;
using AppsFlyer.Maui.Generated;
using AppsFlyer.Maui.Internal;
using AppsFlyer.Maui.RpcCodegen;
using Xunit;

namespace AppsFlyer.Maui.Tests;

[Collection(PlatformOverrideCollection.Name)]
public sealed class FacadeCoverageTests : IDisposable
{
    public void Dispose() => RpcBridge.PlatformOverride = null;

    [Fact]
    public void Every_exposed_method_has_a_csharp_facade()
    {
        var assembly = typeof(AppsFlyerSdk).Assembly;
        var internalOnly = Program.InternalFacades;
        Assert.Equal(internalOnly.Count, ExposedRpcMethods.All.Keys.Count(internalOnly.Contains));

        var missing = ExposedRpcMethods.All
            .Where(kv => !HasInstanceMethod(assembly, kv.Value, internalOnly.Contains(kv.Key)))
            .Select(kv => $"{kv.Key} -> {kv.Value}")
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            missing.Count == 0,
            "ExposedRpcMethods entries missing or with wrong visibility: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData("isSessionReady", true)]
    [InlineData("isSessionReady", false)]
    [InlineData("isStopped", true)]
    [InlineData("isStopped", false)]
    [InlineData("isPreInstalledApp", true)]
    [InlineData("isPreInstalledApp", false)]
    public async Task Boolean_facade_reads_bool_from_result_data(string expectedWire, bool value)
    {
        var transport = new FakeRpcTransport
        {
            DefaultHandler = (request, _) => FakeRpcTransport.EchoSuccess(request, value ? "true" : "false"),
        };
        RpcBridge.PlatformOverride = "android";
        var sdk = new AppsFlyerSdk(new RpcBridge(transport));

        var actual = expectedWire switch
        {
            "isSessionReady" => await sdk.IsSessionReady(),
            "isStopped" => await sdk.IsStopped(),
#pragma warning disable CA1416 // net10.0 test host; PlatformOverride selects android wire
            "isPreInstalledApp" => await sdk.Android.IsPreInstalledApp(),
#pragma warning restore CA1416
            _ => throw new ArgumentOutOfRangeException(nameof(expectedWire)),
        };

        Assert.Equal(value, actual);
        Assert.Contains($"\"method\":\"{expectedWire}\"", Assert.Single(transport.Requests), StringComparison.Ordinal);
    }

    private static bool HasInstanceMethod(Assembly assembly, string target, bool internalOnly)
    {
        var dot = target.IndexOf('.', StringComparison.Ordinal);
        var type = assembly.GetType("AppsFlyer.Maui." + target[..dot]);
        var name = target[(dot + 1)..];
        return type?.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Any(m => m.Name == name && (internalOnly ? m.IsAssembly : m.IsPublic)) == true;
    }
}

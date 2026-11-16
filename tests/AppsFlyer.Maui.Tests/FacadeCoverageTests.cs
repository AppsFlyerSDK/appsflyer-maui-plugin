using System.Reflection;
using AppsFlyer.Maui.Generated;
using AppsFlyer.Maui.Internal;
using AppsFlyer.Maui.RpcCodegen;
using Xunit;

namespace AppsFlyer.Maui.Tests;

[Collection(PlatformOverrideCollection.Name)]
public sealed class FacadeCoverageTests
{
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
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsSessionReady_reads_bool_from_result_data(bool value)
    {
        await WithAndroidSdk(value, async (sdk, transport) =>
        {
            Assert.Equal(value, await sdk.IsSessionReady());
            Assert.Contains("\"method\":\"isSessionReady\"", Assert.Single(transport.Requests), StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsStopped_reads_bool_from_result_data(bool value)
    {
        await WithAndroidSdk(value, async (sdk, transport) =>
        {
            Assert.Equal(value, await sdk.IsStopped());
            Assert.Contains("\"method\":\"isStopped\"", Assert.Single(transport.Requests), StringComparison.Ordinal);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IsPreInstalledApp_reads_bool_from_result_data(bool value)
    {
        await WithAndroidSdk(value, async (sdk, transport) =>
        {
#pragma warning disable CA1416 // net10.0 test host; PlatformOverride selects android wire
            Assert.Equal(value, await sdk.Android.IsPreInstalledApp());
#pragma warning restore CA1416
            Assert.Contains("\"method\":\"isPreInstalledApp\"", Assert.Single(transport.Requests), StringComparison.Ordinal);
        });
    }

    private static async Task WithAndroidSdk(bool value, Func<AppsFlyerSdk, FakeRpcTransport, Task> act)
    {
        var transport = new FakeRpcTransport
        {
            DefaultHandler = (request, _) => FakeRpcTransport.EchoSuccess(request, value ? "true" : "false"),
        };
        RpcBridge.PlatformOverride = "android";
        try
        {
            await act(new AppsFlyerSdk(new RpcBridge(transport)), transport);
        }
        finally
        {
            RpcBridge.PlatformOverride = null;
        }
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

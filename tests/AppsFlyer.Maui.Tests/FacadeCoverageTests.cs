using System.Reflection;
using AppsFlyer.Maui.Generated;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class FacadeCoverageTests
{
    [Fact]
    public void Every_exposed_method_has_a_csharp_facade()
    {
        var assembly = typeof(AppsFlyerSdk).Assembly;

        var missing = ExposedRpcMethods.All
            .Where(kv => !HasInstanceMethod(assembly, kv.Value))
            .Select(kv => $"{kv.Key} -> {kv.Value}")
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            missing.Count == 0,
            "ExposedRpcMethods entries without a C# method: " + string.Join(", ", missing));
    }

    private static bool HasInstanceMethod(Assembly assembly, string target)
    {
        var dot = target.IndexOf('.', StringComparison.Ordinal);
        var type = assembly.GetType("AppsFlyer.Maui." + target[..dot]);
        var name = target[(dot + 1)..];
        return type?.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Any(m => m.Name == name) == true;
    }
}

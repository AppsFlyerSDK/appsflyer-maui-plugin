using AppsFlyer.Maui.Generated;
using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class FacadeCoverageTests
{
    [Fact]
    public void Every_schema_method_is_exposed_or_not_exposed()
    {
        var notExposed = NotExposedRpcMethods.All.ToHashSet(StringComparer.Ordinal);

        var missing = RpcMap.Methods.Keys
            .Where(name => !ExposedRpcMethods.All.Contains(name) && !notExposed.Contains(name))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(
            missing.Count == 0,
            "Schema methods missing from ExposedRpcMethods and NotExposed: " + string.Join(", ", missing));
    }
}

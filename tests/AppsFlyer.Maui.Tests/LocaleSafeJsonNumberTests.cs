using System.Globalization;
using System.Text.Json;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>
/// Regression for DELIVERY-135217: comma-decimal cultures must not corrupt JSON numbers
/// (Unity MiniJSON used CurrentCulture; MAUI uses JsonNode + finite-number coercion).
/// </summary>
public sealed class LocaleSafeJsonNumberTests
{
    // al: one comma culture is enough; Utf8JsonWriter is culture-invariant for all locales
    private const string CommaCulture = "vi-VN";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RpcJson_emits_invariant_decimal_point_under_comma_culture(bool inDictionary)
    {
        WithCulture(CommaCulture, () =>
        {
            var json = (inDictionary
                ? RpcJson.Object(("eventValues", new Dictionary<string, object?> { ["af_revenue"] = 0.0123, ["af_price"] = 1.5 }))
                : RpcJson.Object(("revenue", 0.0123), ("price", 1.5))).ToJsonString();

            Assert.Contains("0.0123", json, StringComparison.Ordinal);
            Assert.Contains("1.5", json, StringComparison.Ordinal);
            Assert.DoesNotContain("0,0123", json, StringComparison.Ordinal);
            Assert.DoesNotContain("1,5", json, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void RpcJson_maps_non_finite_doubles_to_zero()
    {
        WithCulture(CommaCulture, () =>
        {
            var json = RpcJson.Object(
                ("revenue", double.NaN),
                ("latitude", double.PositiveInfinity),
                ("longitude", double.NegativeInfinity)).ToJsonString();

            using var doc = JsonDocument.Parse(json);
            Assert.Equal(0d, doc.RootElement.GetProperty("revenue").GetDouble());
            Assert.Equal(0d, doc.RootElement.GetProperty("latitude").GetDouble());
            Assert.Equal(0d, doc.RootElement.GetProperty("longitude").GetDouble());
            Assert.DoesNotContain("NaN", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Infinity", json, StringComparison.OrdinalIgnoreCase);
        });
    }

    [Fact]
    public void RpcJson_skips_null_properties_but_keeps_nested_nulls()
    {
        using var push = JsonDocument.Parse("""{"aps":{"badge":1}}""");
        var json = RpcJson.Object(
            ("url", null),
            ("awaitResponse", false),
            ("values", new Dictionary<string, object?>
            {
                ["missing"] = null,
                ["count"] = 3L,
                ["items"] = new List<object?> { "a", 2, null },
                ["prices"] = new Dictionary<string, int> { ["x"] = 1 },
                ["kind"] = DayOfWeek.Monday,
            }),
            ("domains", new[] { "a.com", "b.com" }),
            ("pushPayload", new Dictionary<string, JsonElement> { ["data"] = push.RootElement })).ToJsonString();

        Assert.Equal(
            """{"awaitResponse":false,"values":{"missing":null,"count":3,"items":["a",2,null],"prices":{"x":1},"kind":"Monday"},"domains":["a.com","b.com"],"pushPayload":{"data":{"aps":{"badge":1}}}}""",
            json);
    }

    private static void WithCulture(string cultureName, Action action)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}

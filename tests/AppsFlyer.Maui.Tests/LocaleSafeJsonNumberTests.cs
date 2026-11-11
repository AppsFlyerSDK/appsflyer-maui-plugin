using System.Globalization;
using System.Text.Json;
using AppsFlyer.Maui.Internal;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>
/// Regression for DELIVERY-135217: comma-decimal cultures must not corrupt JSON numbers
/// (Unity MiniJSON used CurrentCulture; MAUI uses STJ + finite-number converters).
/// </summary>
public sealed class LocaleSafeJsonNumberTests
{
    // al: one comma culture is enough; STJ is culture-invariant for all locales
    private const string CommaCulture = "vi-VN";

    [Fact]
    public void ToJson_emits_invariant_decimal_point_under_comma_culture()
    {
        WithCulture(CommaCulture, () =>
        {
            var json = RpcBridge.ToJson(new
            {
                monetizationNetwork = "unit",
                mediationNetwork = "applovin",
                currencyIso4217Code = "USD",
                revenue = 0.0123,
            }).GetRawText();

            Assert.Contains("0.0123", json, StringComparison.Ordinal);
            Assert.DoesNotContain("0,0123", json, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void ToJson_dictionary_object_doubles_use_dot_decimal()
    {
        WithCulture(CommaCulture, () =>
        {
            var eventValues = new Dictionary<string, object?>
            {
                ["af_revenue"] = 0.0123,
                ["af_price"] = 1.5,
            };
            var json = RpcBridge.ToJson(new { eventName = "af_purchase", eventValues }).GetRawText();

            Assert.Contains("0.0123", json, StringComparison.Ordinal);
            Assert.Contains("1.5", json, StringComparison.Ordinal);
            Assert.DoesNotContain("0,0123", json, StringComparison.Ordinal);
            Assert.DoesNotContain("1,5", json, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void ToJson_maps_non_finite_doubles_to_zero()
    {
        WithCulture(CommaCulture, () =>
        {
            var json = RpcBridge.ToJson(new
            {
                revenue = double.NaN,
                latitude = double.PositiveInfinity,
                longitude = double.NegativeInfinity,
            }).GetRawText();

            using var doc = JsonDocument.Parse(json);
            Assert.Equal(0d, doc.RootElement.GetProperty("revenue").GetDouble());
            Assert.Equal(0d, doc.RootElement.GetProperty("latitude").GetDouble());
            Assert.Equal(0d, doc.RootElement.GetProperty("longitude").GetDouble());
            Assert.DoesNotContain("NaN", json, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("Infinity", json, StringComparison.OrdinalIgnoreCase);
        });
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

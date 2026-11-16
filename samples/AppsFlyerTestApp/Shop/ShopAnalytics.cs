using System.Diagnostics;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

static class ShopAnalytics
{
    public const string ViewCart = "af_view_cart";
    public const string AddedToCart = "af_added_to_cart";
    public const string RemovedFromCart = "af_removed_from_cart";
    public const string Checkout = "af_check_out";
    public const string ClickOnItem = "af_click_on_item";

    public static void Log(string eventName, Product product) =>
        _ = SafeLogAsync(eventName, ProductValues(product));

    public static void Log(string eventName, IReadOnlyDictionary<string, object?> values) =>
        _ = SafeLogAsync(eventName, values);

    public static Dictionary<string, object?> ProductValues(Product product) => new()
    {
        ["af_content"] = product.Name,
        ["af_price"] = product.Price,
        ["af_currency"] = "USD",
        ["af_content_type"] = "product",
        ["info"] = product.Info,
        ["image"] = product.ImageFile,
    };

    private static async Task SafeLogAsync(string eventName, IReadOnlyDictionary<string, object?> values)
    {
        try
        {
            await AppsFlyerSdk.Default.LogEvent(eventName, values).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"LogEvent({eventName}) failed: {ex.Message}");
        }
    }
}

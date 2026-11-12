namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

static class ShopAnalytics
{
    public const string ViewCart = "af_view_cart";
    public const string AddedToCart = "af_added_to_cart";
    public const string RemovedFromCart = "af_removed_from_cart";
    public const string Checkout = "af_check_out";
    public const string ClickOnItem = "af_click_on_item";

    public static void Log(string eventName, Product product) =>
        _ = AppsFlyerSdk.Default.LogEvent(eventName, ProductValues(product));

    public static void Log(string eventName, IReadOnlyDictionary<string, object?> values) =>
        _ = AppsFlyerSdk.Default.LogEvent(eventName, values);

    public static Dictionary<string, object?> ProductValues(Product product) => new()
    {
        ["af_content"] = product.Name,
        ["af_price"] = product.Price,
        ["af_currency"] = "USD",
        ["af_content_type"] = "product",
        ["info"] = product.Info,
        ["image"] = product.ImageFile,
    };
}

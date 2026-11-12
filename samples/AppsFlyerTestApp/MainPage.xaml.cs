using System.Text.Json;
using AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

public partial class MainPage : ContentPage
{
    static int _sdkStarted;
    readonly CartStore _cart = CartStore.Instance;

    public MainPage()
    {
        InitializeComponent();
        _cart.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(CartStore.Count) or null)
                RefreshBadge();
        };
        RefreshBadge();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        RefreshBadge();
        if (Interlocked.Exchange(ref _sdkStarted, 1) == 0)
        {
            AppsFlyerSdk.Default.ConversionDataReceived += OnConversionData;
            AppsFlyerSdk.Default.DeepLinkReceived += OnDeepLink;
            _ = TestAppRunner.RunAsync();
        }
    }

    void RefreshBadge()
    {
        Dispatcher.Dispatch(() =>
        {
            CartBadgeLabel.Text = _cart.Count.ToString();
            CartBadge.IsVisible = true;
        });
    }

    void OnAddToCartClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: Product product })
            return;
        ShopAnalytics.Log(ShopAnalytics.AddedToCart, product);
        _cart.Add(product);
    }

    async void OnProductImageTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: Product product })
            return;
        ShopAnalytics.Log(ShopAnalytics.ClickOnItem, product);
        await Navigation.PushAsync(new ItemPage(product, AddToCart));
    }

    void AddToCart(Product product)
    {
        ShopAnalytics.Log(ShopAnalytics.AddedToCart, product);
        _cart.Add(product);
    }

    async void OnCartClicked(object? sender, EventArgs e)
    {
        ShopAnalytics.Log(ShopAnalytics.ViewCart, new Dictionary<string, object?>
        {
            ["cart_size"] = _cart.Count,
        });
        await Navigation.PushAsync(new CartPage());
    }

    void OnDismissWelcome(object? sender, EventArgs e) => WelcomeOverlay.IsVisible = false;

    void OnConversionData(object? sender, ConversionDataEventArgs e)
    {
        Dispatcher.Dispatch(() =>
        {
            if (!IsFirstLaunch(e.Data))
                return;

            var product = ProductCatalog.FindByName(ReadString(e.Data, "af_productName"));
            if (product is not null)
            {
                _ = Navigation.PushAsync(new ItemPage(product, AddToCart, ReadDiscount(e.Data)));
                return;
            }

            WelcomeOverlay.IsVisible = true;
        });
    }

    void OnDeepLink(object? sender, DeepLinkEventArgs e)
    {
        if (e.DeepLink.Status != DeepLinkStatus.Found || e.DeepLink.ClickEvent is null)
            return;

        var product = ProductCatalog.FindByName(ReadString(e.DeepLink.ClickEvent, "af_productName"));
        if (product is null)
            return;

        var discount = ReadDiscount(e.DeepLink.ClickEvent);
        Dispatcher.Dispatch(() => _ = Navigation.PushAsync(new ItemPage(product, AddToCart, discount)));
    }

    static bool IsFirstLaunch(IReadOnlyDictionary<string, JsonElement> data)
    {
        if (!data.TryGetValue("is_first_launch", out var value))
            return false;
        var raw = value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
        return bool.TryParse(raw, out var first) && first;
    }

    static string? ReadString(IReadOnlyDictionary<string, JsonElement> data, string key)
    {
        if (!data.TryGetValue(key, out var value))
            return null;
        return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
    }

    static double ReadDiscount(IReadOnlyDictionary<string, JsonElement> data)
    {
        var raw = ReadString(data, "af_discount");
        return double.TryParse(raw, out var d) ? d : 0;
    }
}

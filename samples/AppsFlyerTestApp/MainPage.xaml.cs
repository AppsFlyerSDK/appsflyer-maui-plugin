using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

public partial class MainPage : ContentPage
{
    static int _sdkStarted;
    readonly CartStore _cart = CartStore.Instance;
    Window? _window;

    public MainPage()
    {
        InitializeComponent();
        RefreshBadge();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_window is null)
        {
            _cart.PropertyChanged -= OnCartPropertyChanged;
            _cart.PropertyChanged += OnCartPropertyChanged;
            AppsFlyerSdk.Default.ConversionDataReceived -= OnConversionData;
            AppsFlyerSdk.Default.ConversionDataReceived += OnConversionData;
            AppsFlyerSdk.Default.DeepLinkReceived -= OnDeepLink;
            AppsFlyerSdk.Default.DeepLinkReceived += OnDeepLink;
            if (Window is { } window)
            {
                _window = window;
                window.Destroying += OnWindowDestroying;
            }
        }

        RefreshBadge();
        if (Interlocked.Exchange(ref _sdkStarted, 1) == 0)
            _ = TestAppRunner.RunAsync();
    }

    void OnWindowDestroying(object? sender, EventArgs e)
    {
        if (_window is not null)
        {
            _window.Destroying -= OnWindowDestroying;
            _window = null;
        }

        _cart.PropertyChanged -= OnCartPropertyChanged;
        AppsFlyerSdk.Default.ConversionDataReceived -= OnConversionData;
        AppsFlyerSdk.Default.DeepLinkReceived -= OnDeepLink;
    }

    void OnCartPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CartStore.Count) or null)
            RefreshBadge();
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
        if (!data.TryGetValue("af_discount", out var value))
            return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var n))
            return n;
        if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
            return d;
        return 0;
    }
}

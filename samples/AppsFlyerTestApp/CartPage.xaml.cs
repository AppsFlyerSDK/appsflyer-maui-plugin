using AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

public partial class CartPage : ContentPage
{
    readonly CartStore _cart = CartStore.Instance;
    bool _showingSummary;

    public CartPage()
    {
        InitializeComponent();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Refresh();
    }

    void Refresh()
    {
        if (_showingSummary)
        {
            EmptyState.IsVisible = false;
            FilledState.IsVisible = true;
            return;
        }

        var groups = _cart.Grouped();
        if (groups.Count == 0)
        {
            EmptyState.IsVisible = true;
            FilledState.IsVisible = false;
            return;
        }

        EmptyState.IsVisible = false;
        FilledState.IsVisible = true;
        CartList.ItemsSource = groups;
        TotalLabel.Text = _cart.TotalLabel;
        CheckoutButton.Text = _cart.CheckoutLabel;
    }

    void OnDeleteInvoked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: CartGroup group })
            return;
        ShopAnalytics.Log(ShopAnalytics.RemovedFromCart, group.Product);
        _cart.RemoveAllMatching(group.Product);
        Refresh();
    }

    void OnCheckoutClicked(object? sender, EventArgs e)
    {
        var groups = _cart.Grouped();
        var total = _cart.Total;
        var count = _cart.Count;

        ShopAnalytics.Log(ShopAnalytics.Checkout, new Dictionary<string, object?>
        {
            ["af_revenue"] = total,
            ["af_currency"] = "USD",
            ["af_quantity"] = count,
            ["cart_size"] = count,
        });

        _cart.Clear();
        _showingSummary = true;
        BindableLayout.SetItemsSource(PurchaseLines, groups);
        PurchaseSubLabel.Text = $"{count} item{(count == 1 ? "" : "s")} purchased";
        PurchaseTotalLabel.Text = $"{Product.FormatPrice(total)} USD";
        PurchaseOverlay.IsVisible = true;
    }

    async void OnShareClicked(object? sender, EventArgs e)
    {
        try
        {
            var sdk = AppsFlyerSdk.Default;
            var link = await sdk.GenerateInviteLink(new InviteLinkOptions
            {
                Channel = "app_share",
            });
            await sdk.LogInvite("app_share");
            if (!string.IsNullOrWhiteSpace(link))
                await Share.Default.RequestAsync(new ShareTextRequest { Text = link });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"generateInviteLink failed: {ex.Message}");
        }
    }

    async void OnDoneClicked(object? sender, EventArgs e)
    {
        PurchaseOverlay.IsVisible = false;
        _showingSummary = false;
        await Navigation.PopAsync();
    }

    async void OnBrowseClicked(object? sender, EventArgs e) => await Navigation.PopAsync();
}

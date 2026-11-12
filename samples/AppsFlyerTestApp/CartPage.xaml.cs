using AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

public partial class CartPage : ContentPage
{
    readonly CartStore _cart = CartStore.Instance;
    IReadOnlyList<CartGroup>? _summaryGroups;
    double _summaryTotal;
    int _summaryCount;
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

    async void OnDeleteInvoked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: CartGroup group })
            return;
        ShopAnalytics.Log(ShopAnalytics.RemovedFromCart, group.Product);
        _cart.RemoveAllMatching(group.Product);
        await Navigation.PopAsync();
    }

    void OnCheckoutClicked(object? sender, EventArgs e)
    {
        _summaryGroups = _cart.Grouped();
        _summaryTotal = _cart.Total;
        _summaryCount = _cart.Count;

        ShopAnalytics.Log(ShopAnalytics.Checkout, new Dictionary<string, object?>
        {
            ["af_revenue"] = _summaryTotal,
            ["af_currency"] = "USD",
            ["af_quantity"] = _summaryCount,
            ["cart_size"] = _summaryCount,
        });

        _cart.Clear();
        ShowPurchaseSummary();
    }

    void ShowPurchaseSummary()
    {
        _showingSummary = true;
        PurchaseLines.Children.Clear();
        if (_summaryGroups is not null)
        {
            foreach (var g in _summaryGroups)
            {
                var name = new Label
                {
                    Text = g.NameLabel,
                    FontSize = 15,
                    TextColor = Color.FromArgb("#333333"),
                    LineBreakMode = LineBreakMode.TailTruncation,
                    MaxLines = 1,
                };
                var price = new Label
                {
                    Text = g.PriceLabel,
                    FontSize = 15,
                    FontAttributes = FontAttributes.Bold,
                    TextColor = Color.FromArgb("#333333"),
                };
                var row = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitionCollection
                    {
                        new(GridLength.Star),
                        new(GridLength.Auto),
                    },
                    Padding = new Thickness(0, 6),
                };
                row.Add(name, 0);
                row.Add(price, 1);
                PurchaseLines.Children.Add(row);
            }
        }

        PurchaseSubLabel.Text =
            $"{_summaryCount} item{(_summaryCount == 1 ? "" : "s")} purchased";
        PurchaseTotalLabel.Text = $"{Product.FormatPrice(_summaryTotal)} USD";
        PurchaseOverlay.IsVisible = true;
        Refresh();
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

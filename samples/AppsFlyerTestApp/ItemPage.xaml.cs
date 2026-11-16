using AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

public partial class ItemPage : ContentPage
{
    readonly Action<Product> _addToCart;
    readonly Product _cartProduct;

    public ItemPage(Product product, Action<Product> addToCart, double discountPercent = 0)
    {
        InitializeComponent();
        _addToCart = addToCart;
        Title = product.Name;

        HeroImage.Source = product.Image;
        NameLabel.Text = product.Name;
        InfoLabel.Text = product.Info;

        if (discountPercent > 0)
        {
            var newPrice = product.Price - (product.Price * (discountPercent / 100.0));
            OldPriceLabel.Text = product.PriceLabel;
            OldPriceLabel.IsVisible = true;
            PriceLabel.Text = $"{Product.FormatPrice(newPrice)} USD";
            DiscountLabel.Text = $"{discountPercent:0.#}% OFF";
            DiscountBadge.IsVisible = true;
            _cartProduct = new Product
            {
                Name = product.Name,
                ImageFile = product.ImageFile,
                Image = product.Image,
                Info = product.Info,
                Price = newPrice,
            };
        }
        else
        {
            PriceLabel.Text = product.PriceLabel;
            _cartProduct = product;
        }
    }

    async void OnAddClicked(object? sender, EventArgs e)
    {
        _addToCart(_cartProduct);
        await Navigation.PopAsync();
    }
}

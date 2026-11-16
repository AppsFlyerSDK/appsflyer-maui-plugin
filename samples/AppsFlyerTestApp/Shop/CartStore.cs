using System.ComponentModel;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

public sealed class CartGroup
{
    public required Product Product { get; init; }
    public required int Quantity { get; init; }

    public string NameLabel => Quantity > 1 ? $"{Product.Name} × {Quantity}" : Product.Name;
    public string PriceLabel => $"{Product.FormatPrice(Product.Price * Quantity)} USD";
    public string? UnitLabel => Quantity > 1 ? $"{Product.FormatPrice(Product.Price)} USD each" : null;
    public bool ShowQuantity => Quantity > 1;
}

public sealed class CartStore : INotifyPropertyChanged
{
    public static CartStore Instance { get; } = new();

    readonly List<Product> _items = [];

    public int Count => _items.Count;

    public double Total => _items.Sum(p => p.Price);

    public string TotalLabel => $"{Product.FormatPrice(Total)} USD";

    public string CheckoutLabel => $"Checkout · {TotalLabel}";

    public event PropertyChangedEventHandler? PropertyChanged;

    public void Add(Product product)
    {
        _items.Add(product);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
    }

    public void RemoveAllMatching(Product product)
    {
        _items.RemoveAll(p => p.Name == product.Name && Math.Abs(p.Price - product.Price) < 0.001);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
    }

    public void Clear()
    {
        _items.Clear();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Count)));
    }

    public IReadOnlyList<CartGroup> Grouped() =>
        _items
            .GroupBy(p => $"{p.Name}|{p.Price}")
            .Select(g => new CartGroup
            {
                Product = g.First(),
                Quantity = g.Count(),
            })
            .ToList();
}

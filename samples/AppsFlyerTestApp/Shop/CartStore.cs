using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;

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

    public ObservableCollection<Product> Items { get; } = [];

    public int Count => Items.Count;

    public double Total => Items.Sum(p => p.Price);

    public string TotalLabel => $"{Product.FormatPrice(Total)} USD";

    public string CheckoutLabel => $"Checkout · {TotalLabel}";

    public event PropertyChangedEventHandler? PropertyChanged;

    CartStore()
    {
        Items.CollectionChanged += OnCollectionChanged;
    }

    public void Add(Product product) => Items.Add(product);

    public void RemoveAllMatching(Product product)
    {
        for (var i = Items.Count - 1; i >= 0; i--)
        {
            var p = Items[i];
            if (p.Name == product.Name && Math.Abs(p.Price - product.Price) < 0.001)
                Items.RemoveAt(i);
        }
    }

    public void Clear() => Items.Clear();

    public IReadOnlyList<CartGroup> Grouped() =>
        Items
            .GroupBy(p => $"{p.Name}|{p.Price}")
            .Select(g => new CartGroup
            {
                Product = g.First(),
                Quantity = g.Count(),
            })
            .ToList();

    void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(Count));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(TotalLabel));
        OnPropertyChanged(nameof(CheckoutLabel));
    }

    void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

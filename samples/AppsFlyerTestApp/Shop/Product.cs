namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp.Shop;

public sealed record Product
{
    public required string Name { get; init; }
    public required string ImageFile { get; init; }
    public required double Price { get; init; }
    public required string Info { get; init; }

    public string PriceLabel => $"{FormatPrice(Price)} USD";

    // Local MauiImage — remote UriImageSource stays blank on Android/iOS in this sample.
    public ImageSource Image { get; init; } = default!;

    public static string FormatPrice(double n) =>
        Math.Abs(n % 1) < 0.001 ? ((int)n).ToString() : n.ToString("F2");
}

public static class ProductCatalog
{
    public static IReadOnlyList<Product> All { get; } =
    [
        P("Water melon", "watermelon.jpg", 15, "Summer vibes!"),
        P("Strawberry", "strawberry.jpg", 11, "Strawberry Fields Forever!"),
        P("Peach", "peach.jpg", 12, "Be a peach!"),
        P("Banana", "banana.jpg", 10, "Go bananas!"),
        P("Melon", "melon.jpg", 13, "Summer vibes!"),
        P("Apple", "apple.jpg", 14, "1 apple a day keeps the doctor away! :)"),
    ];

    public static Product? FindByName(string? name) =>
        string.IsNullOrEmpty(name) ? null : All.FirstOrDefault(p => p.Name == name);

    static Product P(string name, string file, double price, string info) => new()
    {
        Name = name,
        ImageFile = file,
        Price = price,
        Info = info,
        Image = ImageSource.FromFile(file),
    };
}

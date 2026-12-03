namespace AppsFlyer.Maui.Samples.Shared;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseAppsFlyer();
        return builder.Build();
    }
}

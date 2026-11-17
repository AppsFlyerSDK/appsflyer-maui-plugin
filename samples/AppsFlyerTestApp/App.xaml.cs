namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

public class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState) =>
        new Window(new NavigationPage(new MainPage())
        {
            BarBackgroundColor = Color.FromArgb("#52C41A"),
            BarTextColor = Colors.White,
        });
}

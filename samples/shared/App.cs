namespace AppsFlyer.Maui.Samples.Shared;

public class App : Application
{
    protected override Window CreateWindow(IActivationState? activationState) => new(new MainPage());
}

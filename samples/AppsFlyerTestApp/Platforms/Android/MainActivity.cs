using Android.App;
using Android.Content.PM;
using Android.OS;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize
        | ConfigChanges.Orientation
        | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize
        | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        // Must run before base.OnCreate: that creates the shop MainPage, whose OnAppearing starts TestAppRunner.
        if (Intent?.GetStringExtra("af_smoke") == "1")
            TestAppRunner.SmokeMode = true;
        base.OnCreate(savedInstanceState);
    }
}

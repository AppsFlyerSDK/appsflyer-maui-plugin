using Android.App;
using Android.Content;
using Android.Content.PM;

namespace AppsFlyer.Maui.Samples.Shared;

// Explicit Name keeps the component stable (.MainActivity) for `am start -n com.appsflyer.engagement/.MainActivity`.
[Activity(
    Name = "com.appsflyer.engagement.MainActivity",
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize
        | ConfigChanges.Orientation
        | ConfigChanges.UiMode
        | ConfigChanges.ScreenLayout
        | ConfigChanges.SmallestScreenSize
        | ConfigChanges.Density)]
[IntentFilter(
    [Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "afqa-maui")]
public class MainActivity : MauiAppCompatActivity;

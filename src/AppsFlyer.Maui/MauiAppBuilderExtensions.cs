using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.LifecycleEvents;

namespace AppsFlyer.Maui;

public static class MauiAppBuilderExtensions
{
    /// <summary>
    /// Registers <see cref="AppsFlyerSdk.Default"/> in DI, wires the main-thread event dispatcher,
    /// and attaches platform lifecycle RPCs. Does not init or start the SDK — call those from app code.
    /// </summary>
    /// <param name="builder">MAUI app builder.</param>
    /// <param name="configure">Optional hook to tweak <see cref="AppsFlyerSdk.Default"/> after host wiring (for example subscribe events early).</param>
    public static MauiAppBuilder UseAppsFlyer(this MauiAppBuilder builder, Action<AppsFlyerSdk>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);

        static void DispatchMain(Action action) => MainThread.BeginInvokeOnMainThread(action);

        // Configure Default early so lifecycle hooks can call it before first DI resolve.
        AppsFlyerSdk.Default.Configure(mainThreadDispatcher: DispatchMain);
        configure?.Invoke(AppsFlyerSdk.Default);

        builder.Services.AddSingleton(sp =>
        {
            var sdk = AppsFlyerSdk.Default;
            sdk.Configure(sp.GetService<ILogger<AppsFlyerSdk>>(), DispatchMain);
            return sdk;
        });

        builder.ConfigureLifecycleEvents(events =>
        {
#if ANDROID
            events.AddAndroid(android =>
            {
                android.OnCreate((activity, savedInstanceState) =>
                {
                    _ = SafeLifecycle(() => AppsFlyerSdk.Default.Android.CollectDataFromLauncherActivity());
                });
                android.OnNewIntent((activity, intent) =>
                {
                    if (intent is not null)
                        activity.Intent = intent;
                });
            });
#elif IOS
            events.AddiOS(ios =>
            {
                ios.FinishedLaunching((app, launchOptions) =>
                {
                    _ = SafeLifecycle(() =>
                        AppsFlyerSdk.Default.iOS.HandleLaunchOptions(ToStringObjectMap(launchOptions)));
                    return false;
                });
                ios.OpenUrl((app, url, options) =>
                {
                    var absolute = url.AbsoluteString;
                    if (!string.IsNullOrEmpty(absolute))
                        _ = SafeLifecycle(() => AppsFlyerSdk.Default.iOS.HandleOpenUrl(absolute));
                    return true;
                });
                ios.SceneOpenUrl((scene, urlContexts) =>
                {
                    foreach (var ctx in urlContexts)
                    {
                        var absolute = ctx.Url?.AbsoluteString;
                        if (!string.IsNullOrEmpty(absolute))
                            _ = SafeLifecycle(() => AppsFlyerSdk.Default.iOS.HandleOpenUrl(absolute));
                    }
                    return true;
                });
                ios.ContinueUserActivity((app, userActivity, restorationHandler) =>
                {
                    var absolute = userActivity.WebPageUrl?.AbsoluteString;
                    if (!string.IsNullOrEmpty(absolute))
                        _ = SafeLifecycle(() =>
                            AppsFlyerSdk.Default.iOS.ContinueUserActivity(absolute, userActivity.ActivityType));
                    return true;
                });
                ios.SceneContinueUserActivity((scene, userActivity) =>
                {
                    var absolute = userActivity.WebPageUrl?.AbsoluteString;
                    if (!string.IsNullOrEmpty(absolute))
                        _ = SafeLifecycle(() =>
                            AppsFlyerSdk.Default.iOS.ContinueUserActivity(absolute, userActivity.ActivityType));
                    return true;
                });
            });
#endif
        });

        return builder;
    }

    private static async Task SafeLifecycle(Func<Task> action)
    {
        try
        {
            await action().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AppsFlyerSdk.Default.Bridge.Logger.LogError(ex, "AppsFlyer lifecycle RPC failed");
        }
    }

#if IOS
    private static IReadOnlyDictionary<string, object?>? ToStringObjectMap(Foundation.NSDictionary? launchOptions)
    {
        if (launchOptions is null || launchOptions.Count == 0)
            return null;

        var map = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var key in launchOptions.Keys)
        {
            if (key is null)
                continue;
            var name = key.ToString();
            if (string.IsNullOrEmpty(name))
                continue;
            map[name] = launchOptions.ObjectForKey(key)?.ToString();
        }

        return map;
    }
#endif
}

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
    public static MauiAppBuilder UseAppsFlyer(this MauiAppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        static void DispatchMain(Action action) => MainThread.BeginInvokeOnMainThread(action);

        // Set on Default early so lifecycle hooks can call it before first DI resolve.
        AppsFlyerSdk.Default.MainThreadDispatcher = DispatchMain;

        builder.Services.AddSingleton(sp =>
        {
            var sdk = AppsFlyerSdk.Default;
            sdk.Bridge.Logger = sp.GetService<ILogger<AppsFlyerSdk>>() ?? sdk.Bridge.Logger;
            return sdk;
        });

        builder.ConfigureLifecycleEvents(events =>
        {
#if ANDROID
            events.AddAndroid(android =>
            {
                android.OnCreate((activity, savedInstanceState) =>
                {
                    if (IsLauncherActivity(activity))
                    {
                        _ = SafeLifecycle(() => AppsFlyerSdk.Default.Android.CollectDataFromLauncherActivity());
                    }
                });
                android.OnNewIntent((activity, intent) =>
                {
                    if (intent is not null)
                    {
                        activity.Intent = intent;
                        _ = SafeLifecycle(() => AppsFlyerSdk.Default.Android.CollectDataFromLauncherActivity());
                    }
                });
            });
#elif IOS
            events.AddiOS(ios =>
            {
                static bool Forward(string? url, Func<string, Task> rpc)
                {
                    if (!string.IsNullOrEmpty(url))
                    {
                        _ = SafeLifecycle(() => rpc(url));
                    }

                    return true;
                }

                ios.FinishedLaunching((app, launchOptions) =>
                {
                    _ = SafeLifecycle(() =>
                        AppsFlyerSdk.Default.iOS.HandleLaunchOptions(ToStringObjectMap(launchOptions)));
                    return false;
                });
                ios.OpenUrl((app, url, options) =>
                    Forward(url.AbsoluteString, u => AppsFlyerSdk.Default.iOS.HandleOpenUrl(u)));
                ios.SceneOpenUrl((scene, urlContexts) =>
                {
                    foreach (var ctx in urlContexts)
                    {
                        Forward(ctx.Url?.AbsoluteString, u => AppsFlyerSdk.Default.iOS.HandleOpenUrl(u));
                    }

                    return true;
                });
                ios.ContinueUserActivity((app, userActivity, restorationHandler) =>
                    Forward(userActivity.WebPageUrl?.AbsoluteString, u => AppsFlyerSdk.Default.iOS.ContinueUserActivity(u, userActivity.ActivityType)));
                ios.SceneContinueUserActivity((scene, userActivity) =>
                    Forward(userActivity.WebPageUrl?.AbsoluteString, u => AppsFlyerSdk.Default.iOS.ContinueUserActivity(u, userActivity.ActivityType)));
            });
#else
            _ = events;
#endif
        });

        return builder;
    }

#if ANDROID || IOS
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
#endif

#if ANDROID
    // al: matches the launch intent's component; a launcher <activity-alias> resolves to the alias name, not its target
    private static bool IsLauncherActivity(global::Android.App.Activity activity)
    {
        var launcher = activity.PackageName is { } package
            ? activity.PackageManager?.GetLaunchIntentForPackage(package)?.Component?.ClassName
            : null;
        return launcher is not null && launcher == activity.ComponentName?.ClassName;
    }
#endif

#if IOS
    private static IReadOnlyDictionary<string, object?>? ToStringObjectMap(Foundation.NSDictionary? launchOptions) =>
        launchOptions is null || launchOptions.Count == 0
            ? null
            : launchOptions.ToDictionary(kv => kv.Key.ToString(), kv => (object?)kv.Value?.ToString(), StringComparer.Ordinal);
#endif
}

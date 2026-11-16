using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Hosting;
using Microsoft.Maui.LifecycleEvents;

namespace AppsFlyer.Maui;

public static class MauiAppBuilderExtensions
{
    /// <summary>
    /// Registers <see cref="AppsFlyerSdk.Default"/> in DI and attaches platform lifecycle RPCs.
    /// Does not init or start the SDK — call those from app code.
    /// C# SDK events stay on the native callback thread (not the UI thread).
    /// </summary>
    public static MauiAppBuilder UseAppsFlyer(this MauiAppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Services.AddSingleton<IMauiInitializeService, LoggerInitializer>();
        builder.Services.AddSingleton(_ => AppsFlyerSdk.Default);

        builder.ConfigureLifecycleEvents(events =>
        {
#if ANDROID
            events.AddAndroid(android =>
            {
                android.OnCreate((activity, savedInstanceState) =>
                {
                    // Cold-start only; process-restore (non-null savedInstanceState) skips collect by design.
                    if (savedInstanceState is null && IsLauncherActivity(activity))
                        _ = SafeLifecycle(() => AppsFlyerSdk.Default.Android.CollectDataFromLauncherActivity());
                });
                android.OnNewIntent((activity, intent) =>
                {
                    if (intent is null)
                        return;

                    activity.Intent = intent;
                    _ = SafeLifecycle(() => AppsFlyerSdk.Default.Android.CollectDataFromLauncherActivity());
                });
            });
#elif IOS
            events.AddiOS(ios =>
            {
                static bool ForwardUrl(string? url, IReadOnlyDictionary<string, object?>? options = null)
                {
                    if (!ShouldForwardUrl(url))
                        return false;

                    _ = SafeLifecycle(() => AppsFlyerSdk.Default.iOS.HandleOpenUrl(url, options));
                    return false;
                }

                static bool ForwardActivity(Foundation.NSUserActivity? userActivity)
                {
                    if (userActivity?.WebPageUrl?.AbsoluteString is { Length: > 0 } url)
                    {
                        _ = SafeLifecycle(() =>
                            AppsFlyerSdk.Default.iOS.ContinueUserActivity(url, userActivity.ActivityType));
                    }

                    return false;
                }

                ios.FinishedLaunching((app, launchOptions) =>
                {
                    _ = SafeLifecycle(() =>
                        AppsFlyerSdk.Default.iOS.HandleLaunchOptions(ToStringObjectMap(launchOptions)));
                    return true;
                });
                ios.OpenUrl((app, url, options) => ForwardUrl(url.AbsoluteString, ToStringObjectMap(options)));
                ios.SceneWillConnect((scene, session, connectionOptions) =>
                {
                    if (connectionOptions?.UrlContexts is { } urlContexts)
                    {
                        foreach (var ctx in urlContexts)
                        {
                            ForwardUrl(ctx.Url?.AbsoluteString, SceneUrlOptions(ctx));
                        }
                    }

                    if (connectionOptions?.UserActivities is { } userActivities)
                    {
                        foreach (var activity in userActivities)
                        {
                            ForwardActivity(activity);
                        }
                    }
                });
                ios.SceneOpenUrl((scene, urlContexts) =>
                {
                    foreach (var ctx in urlContexts)
                    {
                        ForwardUrl(ctx.Url?.AbsoluteString, SceneUrlOptions(ctx));
                    }

                    return false;
                });
                ios.ContinueUserActivity((app, userActivity, restorationHandler) => ForwardActivity(userActivity));
                ios.SceneContinueUserActivity((scene, userActivity) => ForwardActivity(userActivity));
            });
#else
            _ = events;
#endif
        });

        return builder;
    }

    internal static bool IsLauncherComponent(string? launcherClassName, string? activityClassName) =>
        launcherClassName is not null && activityClassName is not null && launcherClassName == activityClassName;

    internal static bool ShouldForwardUrl([NotNullWhen(true)] string? url) => !string.IsNullOrEmpty(url);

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
        return IsLauncherComponent(launcher, activity.ComponentName?.ClassName);
    }
#endif

#if IOS
    private static IReadOnlyDictionary<string, object?>? SceneUrlOptions(UIKit.UIOpenUrlContext ctx) =>
        ctx.Options?.SourceApplication is { Length: > 0 } sourceApp
            ? new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["UIApplicationOpenURLOptionsSourceApplicationKey"] = sourceApp,
            }
            : null;

    private static IReadOnlyDictionary<string, object?>? ToStringObjectMap(Foundation.NSDictionary? launchOptions) =>
        launchOptions is null || launchOptions.Count == 0 ? null : ConvertDictionary(launchOptions);

    private static Dictionary<string, object?> ConvertDictionary(Foundation.NSDictionary dictionary) =>
        dictionary.ToDictionary(kv => kv.Key.ToString(), kv => ConvertObject(kv.Value), StringComparer.Ordinal);

    private static object?[] ConvertArray(Foundation.NSArray array)
    {
        var items = new object?[(int)array.Count];
        for (var i = 0; i < items.Length; i++)
        {
            items[i] = ConvertObject(array.GetItem<Foundation.NSObject>((nuint)i));
        }

        return items;
    }

    private static object? ConvertObject(Foundation.NSObject? value) => value switch
    {
        null or Foundation.NSNull => null,
        Foundation.NSDictionary dict => ConvertDictionary(dict),
        Foundation.NSArray arr => ConvertArray(arr),
        Foundation.NSString str => str.ToString(),
        Foundation.NSNumber num => ConvertNumber(num),
        Foundation.NSUrl url => url.AbsoluteString,
        _ => value.ToString(),
    };

    private static object ConvertNumber(Foundation.NSNumber num) => num.ObjCType switch
    {
        "c" or "B" or "bool" => num.BoolValue,
        "f" or "d" => num.DoubleValue,
        "Q" => num.UInt64Value,
        _ => num.Int64Value,
    };
#endif

    private sealed class LoggerInitializer : IMauiInitializeService
    {
        public void Initialize(IServiceProvider services) =>
            AppsFlyerSdk.Default.Bridge.Logger = services.GetService<ILogger<AppsFlyerSdk>>() ?? AppsFlyerSdk.Default.Bridge.Logger;
    }
}

using Foundation;
using UIKit;

namespace AppsFlyer.Maui.Samples.Shared;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    /// <summary>
    /// <c>simctl launch … -deepLinkURL &lt;url&gt;</c> is replayed through <c>OpenUrl</c> (same AppsFlyer path as a
    /// custom-scheme open), because <c>simctl openurl</c> shows an "Open in…?" prompt that CI cannot dismiss.
    /// The delay lets the auto-run reach Init first.
    /// </summary>
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        var result = base.FinishedLaunching(application, launchOptions);
        if (LaunchArgDeepLink() is { } url)
            NSTimer.CreateScheduledTimer(5, false, _ => OpenUrl(application, url, new NSDictionary()));
        return result;
    }

    static NSUrl? LaunchArgDeepLink()
    {
        var args = NSProcessInfo.ProcessInfo.Arguments;
        var index = Array.IndexOf(args, "-deepLinkURL");
        // simctl also surfaces `-key value` launch pairs as transient NSUserDefaults.
        var raw = index >= 0 && index + 1 < args.Length
            ? args[index + 1]
            : NSUserDefaults.StandardUserDefaults.StringForKey("deepLinkURL");
        return string.IsNullOrEmpty(raw) ? null : NSUrl.FromString(raw);
    }
}

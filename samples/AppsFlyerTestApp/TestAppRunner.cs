#if IOS
using AppTrackingTransparency;
using Microsoft.Maui.ApplicationModel;
#endif

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

/// <summary>
/// Cross-platform acceptance: UseAppsFlyer → RegisterDeepLinkListener → Init → SetDebug /
/// RegisterConversionListener / RegisterSessionReadyListener → ATT (iOS) → Start → LogEvent.
/// In smoke mode it also logs <c>AF_SMOKE</c> markers that <c>make smoke-android</c> / <c>make smoke-ios</c> wait for.
/// </summary>
internal static class TestAppRunner
{
    // Matches XamariniOSBinding Sample.NuGet AppInviteOneLinkID.
    // https://test-temp.onelink.me/Cw47/98rek62h
    public const string ShopInviteOneLinkId = "E2bM";

    static readonly TimeSpan SmokeTimeout = TimeSpan.FromSeconds(90);
    static int _running;
    static int _smokeResultLogged;

    /// <summary>
    /// iOS: <c>SIMCTL_CHILD_AF_SMOKE=1 xcrun simctl launch …</c>. Android has no launch env, so
    /// <c>MainActivity</c> sets this from the <c>af_smoke</c> intent extra.
    /// </summary>
    public static bool SmokeMode { get; set; } = Environment.GetEnvironmentVariable("AF_SMOKE") == "1";

    public static async Task RunAsync()
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            Log("already running; ignore");
            return;
        }

        if (SmokeMode)
            _ = Task.Delay(SmokeTimeout).ContinueWith(_ => SmokeResult($"FAIL reason=timeout after {SmokeTimeout.TotalSeconds}s"), TaskScheduler.Default);
        try
        {
            var sdk = AppsFlyerSdk.Default;
            var sessionReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var conversionSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var firstEvent = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            var startInvoked = 0;

            void OnConversion(object? _, ConversionDataEventArgs e)
            {
                Log($"conversion data keys={e.Data.Count}");
                firstEvent.TrySetResult(nameof(AppsFlyerSdk.ConversionDataReceived));
                conversionSeen.TrySetResult();
            }

            void OnConversionFailed(object? _, ConversionDataFailedEventArgs e)
            {
                Log($"conversion failed → {e.Error ?? e.Message ?? "unknown"} code={e.Code}");
                firstEvent.TrySetResult(nameof(AppsFlyerSdk.ConversionDataFailed));
                conversionSeen.TrySetResult();
            }

            void OnDeepLink(object? _, DeepLinkEventArgs e) =>
                Log($"deep link → status={e.DeepLink.Status} error={e.DeepLink.Error}");

            async void OnSessionReady(object? _, SessionReadyEventArgs e)
            {
                firstEvent.TrySetResult(nameof(AppsFlyerSdk.SessionReady));
                sessionReady.TrySetResult();
                if (Interlocked.CompareExchange(ref startInvoked, 1, 0) != 0)
                    return;

                try
                {
                    await StartAfterAttAsync(sdk).ConfigureAwait(false);
                    Log("Start ok");
                    started.TrySetResult();
                }
                catch (Exception ex)
                {
                    Log($"Start failed → {ex.GetType().Name}: {ex.Message}");
                    started.TrySetException(ex);
                }
            }

            sdk.ConversionDataReceived += OnConversion;
            sdk.ConversionDataFailed += OnConversionFailed;
            sdk.DeepLinkReceived += OnDeepLink;
            sdk.SessionReady += OnSessionReady;

            try
            {
                // Deep-link before Init. Conversion/session listeners after Init (iOS throws if earlier).
                await sdk.RegisterDeepLinkListener().ConfigureAwait(false);
                Log("RegisterDeepLinkListener ok");

                var devKey = ResolveDevKey();
#if IOS
                await sdk.Init(devKey, ResolveAppleAppId()).ConfigureAwait(true);
#else
                await sdk.Init(devKey).ConfigureAwait(true);
#endif
                Log("Init ok");
                Smoke("step=init ok");

                if (!SmokeMode || Environment.GetEnvironmentVariable("AF_SMOKE_DEBUG") == "1")
                    await sdk.SetDebug(true).ConfigureAwait(false);
                await sdk.SetAppInviteOneLink(ShopInviteOneLinkId).ConfigureAwait(false);
                await sdk.SetCurrencyCode("USD").ConfigureAwait(false);
                await sdk.SetCustomerUserId("maui-shop-demo-user").ConfigureAwait(false);
#if IOS
                await sdk.iOS.SetCurrentDeviceLanguage("EN").ConfigureAwait(false);
#endif
                Log("shop config ok (OneLink/currency/CUID)");

                await sdk.RegisterConversionListener().ConfigureAwait(false);
                await sdk.RegisterSessionReadyListener().ConfigureAwait(false);
                Log("listeners ok");

                var readyCompleted = await Task.WhenAny(sessionReady.Task, Task.Delay(TimeSpan.FromSeconds(15)))
                    .ConfigureAwait(false);
                if (readyCompleted != sessionReady.Task && Interlocked.CompareExchange(ref startInvoked, 1, 0) == 0)
                {
                    sdk.SessionReady -= OnSessionReady;
                    Log("SessionReady timed out; calling Start explicitly");
                    await StartAfterAttAsync(sdk).ConfigureAwait(false);
                    started.TrySetResult();
                }
                else
                {
                    await started.Task.ConfigureAwait(false);
                }
                Smoke("step=start ok");

                var version = await sdk.GetSdkVersion().ConfigureAwait(false);
                Log($"GetSdkVersion → {version}");
                if (SmokeMode && string.IsNullOrWhiteSpace(version))
                    throw new InvalidOperationException("GetSdkVersion returned empty");
                Smoke($"step=sdkVersion ok value={version}");

                var uid = await sdk.GetAppsFlyerUID().ConfigureAwait(false);
                Log("uid ok");
                if (SmokeMode && string.IsNullOrWhiteSpace(uid))
                    throw new InvalidOperationException("GetAppsFlyerUID returned empty");
                Smoke("step=uid ok");

                await sdk.LogAdRevenue(
                        monetizationNetwork: "AF-AdNetwork",
                        mediationNetwork: "directMonetizationNetwork",
                        currencyIso4217Code: "USD",
                        revenue: 1.23,
                        additionalParameters: new Dictionary<string, string>
                        {
                            ["customParam1"] = "value1",
                            ["customParam2"] = "value2",
                        })
                    .ConfigureAwait(false);
                Log("LogAdRevenue ok");
                Smoke("step=logAdRevenue ok");

                await sdk.LogEvent(
                        "af_maui_acceptance",
                        new Dictionary<string, object?> { ["af_source"] = "acceptance" })
                    .ConfigureAwait(false);
                Log("LogEvent ok");
                Smoke("step=logEvent ok");

                var conversionDone = await Task.WhenAny(conversionSeen.Task, Task.Delay(TimeSpan.FromSeconds(20)))
                    .ConfigureAwait(false);
                if (conversionDone != conversionSeen.Task)
                    Log("conversion callback timed out");

                if (SmokeMode)
                {
                    var eventName = await firstEvent.Task.ConfigureAwait(false);
                    Smoke($"step=event ok name={eventName}");
                    SmokeResult("PASS");
                }

                Log("ACCEPTANCE_OK");
            }
            finally
            {
                sdk.ConversionDataReceived -= OnConversion;
                sdk.ConversionDataFailed -= OnConversionFailed;
                sdk.DeepLinkReceived -= OnDeepLink;
                sdk.SessionReady -= OnSessionReady;
            }
        }
        catch (Exception ex)
        {
            Log($"ACCEPTANCE_FAIL {ex.GetType().Name}: {ex.Message}");
            SmokeResult($"FAIL reason={ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }

    /// <summary>
    /// iOS SDK 7: request ATT inside the SessionReady path, then Start. Android starts immediately.
    /// </summary>
    static async Task StartAfterAttAsync(AppsFlyerSdk sdk)
    {
#if IOS
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var status = ATTrackingManager.TrackingAuthorizationStatus;
            if (!SmokeMode && status == ATTrackingManagerAuthorizationStatus.NotDetermined)
            {
                status = await ATTrackingManager.RequestTrackingAuthorizationAsync().ConfigureAwait(true);
            }

            Log($"ATT → {status}");
        }).ConfigureAwait(false);
#endif
        await sdk.Start().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
    }

    // AF_* env for smoke/CI; SampleEnv for local UI / Android adb.
    static string ResolveDevKey() =>
        Environment.GetEnvironmentVariable("AF_DEV_KEY") is { Length: > 0 } key ? key : SampleEnv.DevKey;

#if IOS
    static string ResolveAppleAppId() =>
        Environment.GetEnvironmentVariable("AF_APPLE_APP_ID") is { Length: > 0 } id ? id : SampleEnv.AppleAppId;
#endif

    static void Smoke(string message)
    {
        if (SmokeMode)
            Log($"AF_SMOKE {message}");
    }

    static void SmokeResult(string result)
    {
        if (SmokeMode && Interlocked.Exchange(ref _smokeResultLogged, 1) == 0)
            Log($"AF_SMOKE RESULT={result}");
    }

    static void Log(string message)
    {
        if (SmokeMode && !message.StartsWith("AF_SMOKE", StringComparison.Ordinal))
            return;

        var line = $"[testapp] {message}";
        Console.WriteLine(line);
#if ANDROID
        Android.Util.Log.Info("AFTestApp", line);
#endif
    }
}

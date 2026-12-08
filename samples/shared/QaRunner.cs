using System.Text.Json;
using AppsFlyer.Maui.Samples.Shared;

namespace AppsFlyer.Maui.Samples.Shared;

/// <summary>
/// Headless auto-run for the tooling test-app contract, mirroring the Flutter example's <c>main_page.dart</c>:
/// listeners → init → pre-start APIs → start (from SessionReady) → post-start APIs → standard events →
/// E2E-004 custom event → manual deferred deep link → E2E-005 identity round-trip → E2E-006 stop/resume.
/// </summary>
internal static class QaRunner
{
    const string CustomerUserId = "e2e_user_42";
    const string CurrencyCode = "EUR";

    static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(10);
    static readonly TimeSpan SessionReadyTimeout = TimeSpan.FromSeconds(15);
    static readonly TimeSpan ConversionTimeout = TimeSpan.FromSeconds(90);
    static readonly TimeSpan DeepLinkTimeout = TimeSpan.FromSeconds(15);

    static readonly Dictionary<string, object?> AdditionalData = new()
    {
        ["tenant"] = "qa_eu",
        ["experiment"] = "rc_pipeline_v1",
    };

    static readonly TaskCompletionSource FirstStartDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
    // Must complete before stop(true) so the cold-launch is_first_launch check sees real install data.
    static readonly TaskCompletionSource ConversionSeen = new(TaskCreationOptions.RunContinuationsAsynchronously);
    static readonly TaskCompletionSource DeepLinkSeen = new(TaskCreationOptions.RunContinuationsAsynchronously);
    static int _running;
    static int _startIssued;
    static bool _startOk;

    static AppsFlyerSdk Sdk => AppsFlyerSdk.Default;

    public static async Task RunAsync()
    {
        if (Interlocked.Exchange(ref _running, 1) != 0)
            return;

        AfQaLogger.Init();
        E2eStatus.BeginColdSuiteIfNeeded(LaunchedWithDeepLink());
        // al: one continuous auto-run covers 001+004+005+006; runner phases are external log checks
        E2eStatus.SetPhase("Auto-run");

        var devKey = Resolve("DEV_KEY", "AF_DEV_KEY", QaEnv.DevKey);
        if (devKey is null)
        {
            ExitForConfig("DEV_KEY missing");
            return;
        }

        var appId = Resolve("APP_ID", "AF_APPLE_APP_ID", QaEnv.AppId);
        if (appId is null && OperatingSystem.IsIOS())
        {
            ExitForConfig("APP_ID missing");
            return;
        }

        Sdk.DeepLinkReceived += OnDeepLink;
        Sdk.ConversionDataReceived += OnConversionData;
        Sdk.ConversionDataFailed += OnConversionDataFailed;
        Sdk.SessionReady += OnSessionReady;

        var e2e001Done = false;
        try
        {
            await Call("disableAutomaticDeferredDeepLink", () => Sdk.DisableAutomaticDeferredDeepLink(), "result: true");
            // Before init: Android resolves the launch deep link during init and skips it with no listener.
            await Call("registerDeepLinkListener", () => Sdk.RegisterDeepLinkListener(), "result: true");
            if (!await Call("init", () => Sdk.Init(devKey, appId), "result: SUCCESS"))
            {
                AfQaLogger.Error("startSDK", "init failed");
                E2eStatus.Set("E2E-001", false);
                return;
            }

            await Call("enableDebug", () => Sdk.SetDebug(true), "result: true");
            await Call("registerConversionListener", () => Sdk.RegisterConversionListener(), "result: true");

            await RunIdentityApisAsync();
            AfQaLogger.AutoApis("--- Pre-start auto APIs complete ---");

            // start() is issued from SessionReady, once per foreground session.
            await Call("registerSessionReadyListener", () => Sdk.RegisterSessionReadyListener(), "result: true");
            if (await Task.WhenAny(FirstStartDone.Task, Task.Delay(SessionReadyTimeout)) != FirstStartDone.Task)
            {
                AfQaLogger.Error("onSessionReady", $"not received within {SessionReadyTimeout.TotalSeconds}s; starting explicitly");
                await StartSdkAsync();
            }

            await RunPostStartApisAsync();
            await RunStandardEventsAsync();
            E2eStatus.Set("E2E-001", _startOk);
            e2e001Done = true;

            await RunCustomEventAsync();

            if (await Task.WhenAny(ConversionSeen.Task, Task.Delay(ConversionTimeout)) != ConversionSeen.Task)
                AfQaLogger.Error("onInstallConversionData", "code=-1 msg=gcd_timeout");

            await RunDeferredDeepLinkAsync();
            await RunIdentityCheckAsync();
            await RunStopResumeAsync();
        }
        catch (Exception ex)
        {
            AfQaLogger.Error("afStart", Describe(ex));
            if (!e2e001Done)
                E2eStatus.Set("E2E-001", false);
        }
        finally
        {
            AfQaLogger.AutoApis("--- Auto run complete ---");
            E2eStatus.SetPhase("Waiting for deep links");
        }
    }

    static async Task StartSdkAsync()
    {
        // Once per run: the timeout fallback and a late SessionReady must not both call Start.
        if (Interlocked.Exchange(ref _startIssued, 1) != 0)
        {
            await FirstStartDone.Task;
            return;
        }

        try
        {
            await Sdk.Start().WaitAsync(StartTimeout);
            AfQaLogger.Result("startSDK", "SUCCESS");
            _startOk = true;
        }
        catch (Exception ex)
        {
            AfQaLogger.Error("startSDK", Describe(ex));
            _startOk = false;
        }
        finally
        {
            FirstStartDone.TrySetResult();
        }
    }

    static async Task RunIdentityApisAsync()
    {
        await Call("setCurrencyCode", () => Sdk.SetCurrencyCode(CurrencyCode), $"result: {CurrencyCode}");
        await Call("setCustomerUserId", () => Sdk.SetCustomerUserId(CustomerUserId), $"result: {CustomerUserId}");
        await Call("setAdditionalData", () => Sdk.SetAdditionalData(AdditionalData), $"keys={AfQaLogger.Format(AdditionalData.Keys)}");
    }

    static async Task RunPostStartApisAsync()
    {
        await Call("getSDKVersion", () => Sdk.GetSdkVersion());
        await Call("getAppsFlyerUID", () => Sdk.GetAppsFlyerUID());
        AfQaLogger.AutoApis("--- Post-start auto APIs complete ---");
    }

    static async Task RunStandardEventsAsync()
    {
        var device = Microsoft.Maui.Devices.DeviceInfo.Current;
        await LogEventAsync("af_demo_launch", new Dictionary<string, object?>
        {
            ["platform"] = device.Platform.ToString(),
            ["os_version"] = device.VersionString,
        });
        await LogEventAsync("af_purchase", new Dictionary<string, object?>
        {
            ["af_revenue"] = 19.99,
            ["af_currency"] = CurrencyCode,
            ["af_content_id"] = "id_42",
        }, "logEvent: af_purchase sent");
        await LogEventAsync("af_content_view", new Dictionary<string, object?>
        {
            ["af_content_id"] = "id_42",
            ["af_content_type"] = "demo",
        }, "logEvent: af_content_view sent");
    }

    // iOS needs awaitResponse so result: true confirms HTTP 200 (os_log omits request bodies);
    // Android AppsFlyerRPC enforces a hardcoded 5s callback timeout that trips when cold-start
    // RC_CDN + CONVERSION + GAID_retry queue behind launch, while e2e verifies native preparing data directly.
    static bool AwaitEventResponse => OperatingSystem.IsIOS();

    // E2E-004: one value per wire type (double, string, int, bool, nested map).
    static async Task RunCustomEventAsync()
    {
        var ok = await LogEventAsync("af_qa_custom_purchase", new Dictionary<string, object?>
        {
            ["af_revenue"] = 42.5,
            ["af_currency"] = CurrencyCode,
            ["af_quantity"] = 2,
            ["is_test_event"] = true,
            ["metadata"] = new Dictionary<string, object?>
            {
                ["tenant"] = "qa_eu",
                ["experiment"] = "rc_pipeline_v1",
                ["ab_variant"] = "B",
            },
        }, awaitResponse: AwaitEventResponse);
        E2eStatus.Set("E2E-004", ok);
    }

    // Runs after conversion data, so an automatic DDL request would already have answered: on the first launch
    // no deep link may arrive before the call. Waits for the callback so stop(true) can't race it; on later
    // launches native ignores the call and the wait times out.
    static async Task RunDeferredDeepLinkAsync()
    {
        AfQaLogger.Log("performDeferredDeepLinking", $"deep link before call: {(DeepLinkSeen.Task.IsCompleted ? "true" : "false")}");
        if (await Call("performDeferredDeepLinking", () => Sdk.PerformDeferredDeepLinking(), "result: true"))
            await Task.WhenAny(DeepLinkSeen.Task, Task.Delay(DeepLinkTimeout));
    }

    // E2E-005: re-apply identity setters after start, then an event that carries them.
    static async Task RunIdentityCheckAsync()
    {
        await RunIdentityApisAsync();
        var ok = await LogEventAsync("af_qa_identity_check", new Dictionary<string, object?>
        {
            ["check"] = "identity",
        }, awaitResponse: AwaitEventResponse);
        E2eStatus.Set("E2E-005", ok);
    }

    // E2E-006: af_qa_suppressed must not reach the server; af_qa_resumed must.
    static async Task RunStopResumeAsync()
    {
        try
        {
            // Give Android's queued af_qa_identity_check task a moment to start before stop(true) clears pending tasks.
            if (OperatingSystem.IsAndroid())
                await Task.Delay(TimeSpan.FromSeconds(2));

            var stopOk = await Call("stop", () => Sdk.Stop(true), "result: true");
            // awaitResponse synchronizes on the native SDK task rejecting while stopped (Android queues
            // the INAPP task even while stopped and checks isStopped() when the task executes).
            var suppressedOk = await LogSuppressedEventAsync();
            var resumeOk = await Call("stop", () => Sdk.Stop(false), "result: false");
            var resumedOk = await LogEventAsync("af_qa_resumed", new Dictionary<string, object?>(), awaitResponse: AwaitEventResponse);
            E2eStatus.Set("E2E-006", stopOk && suppressedOk && resumeOk && resumedOk);
        }
        catch (Exception ex)
        {
            AfQaLogger.Error("stop", Describe(ex));
            E2eStatus.Set("E2E-006", false);
        }
    }

    static async Task<bool> LogSuppressedEventAsync()
    {
        var values = new Dictionary<string, object?>();
        AfQaLogger.Log("logEvent", $"name=af_qa_suppressed params={AfQaLogger.Format(values)}");
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await Sdk.LogEvent("af_qa_suppressed", values, awaitResponse: true, cancellationToken: cts.Token);
            // If native SDK reports success while stopped, surface it as false without tripping no_log_event_error.
            AfQaLogger.Result("logEvent(af_qa_suppressed)", false);
            return false;
        }
        catch (AppsFlyerException ex) when (IsStopTrackingError(ex))
        {
            // Expected: native SDK invoked onError(STOP_TRACKING) and dropped the HTTP request.
            AfQaLogger.Log("logEvent(af_qa_suppressed)", $"suppressed: {Describe(ex)}");
            AfQaLogger.Result("logEvent(af_qa_suppressed)", true);
            return true;
        }
        catch (AppsFlyerException ex)
        {
            // Any other SDK/protocol error (not initialized, bad params, bridge fault) is not proof of suppression.
            AfQaLogger.Error("logEvent(af_qa_suppressed)", Describe(ex));
            return false;
        }
        catch (OperationCanceledException)
        {
            AfQaLogger.Result("logEvent(af_qa_suppressed)", false);
            return false;
        }
    }

    // iOS 7.x returns Sdk code 11 with message "logEvent completed with error" (no "stop" text).
    // Android may surface "stop" in the message; either signal means native dropped the HTTP send.
    static bool IsStopTrackingError(AppsFlyerException ex) =>
        ex.Kind == AppsFlyerExceptionKind.Sdk
        && (ex.Code == 11 || ex.Message.Contains("stop", StringComparison.OrdinalIgnoreCase));

    static async Task<bool> LogEventAsync(
        string name,
        IReadOnlyDictionary<string, object?> values,
        string? resultTag = null,
        bool awaitResponse = false)
    {
        AfQaLogger.Log("logEvent", $"name={name} params={AfQaLogger.Format(values)}");
        var ok = await Call("logEvent", () => Sdk.LogEvent(name, values, awaitResponse), successMessage: null);
        AfQaLogger.Result(resultTag ?? $"logEvent({name})", ok);
        return ok;
    }

    static async Task<bool> Call(string tag, Func<Task> body, string? successMessage)
    {
        try
        {
            await body();
            if (successMessage is not null)
                AfQaLogger.Log(tag, successMessage);
            return true;
        }
        catch (Exception ex)
        {
            AfQaLogger.Error(tag, Describe(ex));
            return false;
        }
    }

    static async Task Call<T>(string tag, Func<Task<T>> body)
    {
        try
        {
            AfQaLogger.Result(tag, await body());
        }
        catch (Exception ex)
        {
            AfQaLogger.Error(tag, Describe(ex));
        }
    }

    static async void OnSessionReady(object? sender, SessionReadyEventArgs e)
    {
        AfQaLogger.Callback("onSessionReady", null);
        await StartSdkAsync();
    }

    static void OnConversionData(object? sender, ConversionDataEventArgs e)
    {
        AfQaLogger.Callback("onInstallConversionData", e.Data);
        ConversionSeen.TrySetResult();
    }

    static void OnConversionDataFailed(object? sender, ConversionDataFailedEventArgs e)
    {
        AfQaLogger.Error("onInstallConversionData", $"code={AfQaLogger.Format(e.Code)} msg={e.Error ?? e.Message}");
        ConversionSeen.TrySetResult();
    }

    static void OnDeepLink(object? sender, DeepLinkEventArgs e)
    {
        var dl = e.DeepLink;
        var payload = dl.ClickEvent ?? new Dictionary<string, JsonElement>();
        object? deepLinkValue = payload.TryGetValue("deep_link_value", out var value) ? value : null;
        var error = dl.Error is null ? "" : $", error={dl.Error}";
        AfQaLogger.Callback(
            "onDeepLinking",
            $"status={QaStatus(dl.Status)}, deepLinkValue={AfQaLogger.Format(deepLinkValue)}{error}, payload={AfQaLogger.Format(payload)}");
        DeepLinkSeen.TrySetResult();

        // al: plan URLs use deep_link_value=qa_deeplink_bg|fg (both non-deferred); never Fail if missing
        var valueText = AfQaLogger.Format(deepLinkValue);
        if (valueText.Contains("qa_deeplink_bg", StringComparison.Ordinal))
        {
            E2eStatus.SetPhase("Phase 2 — Background deep link");
            E2eStatus.Set("E2E-002", true);
        }
        else if (valueText.Contains("qa_deeplink_fg", StringComparison.Ordinal))
        {
            E2eStatus.SetPhase("Phase 3 — Foreground deep link");
            E2eStatus.Set("E2E-003", true);
        }
    }

    static bool LaunchedWithDeepLink()
    {
#if IOS
        return !string.IsNullOrEmpty(Foundation.NSUserDefaults.StandardUserDefaults.StringForKey("deepLinkURL"));
#else
        return false;
#endif
    }

    // Flutter plan patterns are written against these legacy enum spellings.
    static string QaStatus(DeepLinkStatus status) => status switch
    {
        DeepLinkStatus.Found => "Status.FOUND",
        DeepLinkStatus.NotFound => "Status.NOT_FOUND",
        DeepLinkStatus.Failure => "Status.ERROR",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null),
    };

    static string Describe(Exception ex) => ex is AppsFlyerException af
        ? $"code={AfQaLogger.Format(af.Code)} msg={af.Message}"
        : $"{ex.GetType().Name}: {ex.Message}";

    // Launch env (e.g. SIMCTL_CHILD_DEV_KEY) wins over the build-time .env value.
    static string? Resolve(string key, string legacyKey, string buildValue) =>
        new[] { Environment.GetEnvironmentVariable(key), Environment.GetEnvironmentVariable(legacyKey), buildValue }
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

    static void ExitForConfig(string reason)
    {
        AfQaLogger.Log("CONFIG", reason);
        Environment.Exit(0);
    }
}

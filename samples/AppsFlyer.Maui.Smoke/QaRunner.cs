using System.Text.Json;
using AppsFlyer.Maui.Samples.Shared;
#if IOS
using Foundation;
#endif

namespace AppsFlyer.Maui.Samples.Smoke;

/// <summary>
/// Auto-run for the AF QA contract. Order: RegisterDeepLinkListener → Init → pre-start APIs →
/// listeners → (SessionReady) → Start → post-start APIs (events, custom event, stop/resume toggle).
/// Every step logs <c>[AF_QA]…</c> lines that .af-e2e / .af-smoke plans assert on.
/// </summary>
internal static class QaRunner
{
    // Values asserted by E2E-005 (identity round-trip).
    const string IdentityUserId = "e2e_user_42";
    const string IdentityCurrency = "EUR";

    static readonly Dictionary<string, object?> IdentityData = new()
    {
        ["tenant"] = "qa_eu",
        ["experiment"] = "rc_pipeline_v1",
    };

    static readonly TimeSpan SessionReadyTimeout = TimeSpan.FromSeconds(15);
    static int _running;

    public static Task RunOnceAsync() =>
        Interlocked.CompareExchange(ref _running, 1, 0) == 0 ? RunAsync() : Task.CompletedTask;

    static async Task RunAsync()
    {
        E2eStatus.BeginColdSuiteIfNeeded(LaunchedWithDeepLink());
        // al: one continuous auto-run covers 001+004+005+006; runner phases are external log checks
        E2eStatus.SetPhase("Auto-run");

        var sdk = AppsFlyerSdk.Default;
        var sessionReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnConversion(object? _, ConversionDataEventArgs e)
        {
            var isFirstLaunch = e.Data.TryGetValue("is_first_launch", out var v) ? v.ToString().ToLowerInvariant() : "unknown";
            AfDemoLogger.Log("[CALLBACK][onInstallConversionData]",
                $"is_first_launch: {isFirstLaunch} data={JsonSerializer.Serialize(e.Data)}");
        }

        void OnConversionFailed(object? _, ConversionDataFailedEventArgs e) =>
            AfDemoLogger.Log("[CALLBACK][onInstallConversionDataFailure]",
                $"error={e.Error ?? e.Message ?? "unknown"} code={e.Code}");

        void OnDeepLink(object? _, DeepLinkEventArgs e) => LogDeepLink(e.DeepLink);

        void OnSessionReady(object? _, SessionReadyEventArgs e)
        {
            AfDemoLogger.Log("[CALLBACK][onSessionReady]", "fired");
            sessionReady.TrySetResult();
        }

        sdk.ConversionDataReceived += OnConversion;
        sdk.ConversionDataFailed += OnConversionFailed;
        sdk.DeepLinkReceived += OnDeepLink;
        sdk.SessionReady += OnSessionReady;

        try
        {
            await PreStartAsync(sdk).ConfigureAwait(false);
            await StartAsync(sdk, sessionReady.Task).ConfigureAwait(false);
            await PostStartAsync(sdk).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            AfDemoLogger.Log("[AUTO_APIS]", $"error: {ex.GetType().Name}: {ex.Message}");
            if (E2eStatus.Get("E2E-001") is null)
                E2eStatus.Set("E2E-001", false);
        }
        finally
        {
            // Keep deep-link and conversion handlers attached: deep links arrive long after auto-run ends.
            sdk.SessionReady -= OnSessionReady;
            Interlocked.Exchange(ref _running, 0);
            E2eStatus.SetPhase("Waiting for deep links");
        }
    }

    static async Task PreStartAsync(AppsFlyerSdk sdk)
    {
        await sdk.RegisterDeepLinkListener().ConfigureAwait(false);
        AfDemoLogger.Log("[registerDeepLinkListener]", "result: ok");

#if IOS
        await sdk.Init(ResolveDevKey(), ResolveAppleAppId()).ConfigureAwait(false);
#else
        await sdk.Init(ResolveDevKey()).ConfigureAwait(false);
#endif
        AfDemoLogger.Log("[init]", "result: ok");

        await sdk.SetDebug(true).ConfigureAwait(false);
        AfDemoLogger.Log("[setDebug]", "result: true");

        await sdk.SetCustomerUserId(IdentityUserId).ConfigureAwait(false);
        AfDemoLogger.Log("[setCustomerUserId]", $"result: {IdentityUserId}");

        await sdk.SetCurrencyCode(IdentityCurrency).ConfigureAwait(false);
        AfDemoLogger.Log("[setCurrencyCode]", $"result: {IdentityCurrency}");

        await sdk.SetAdditionalData(IdentityData).ConfigureAwait(false);
        AfDemoLogger.Log("[setAdditionalData]", $"result: keys={string.Join(",", IdentityData.Keys)}");

        // Conversion/session listeners go after Init (iOS throws if registered earlier).
        await sdk.RegisterConversionListener().ConfigureAwait(false);
        await sdk.RegisterSessionReadyListener().ConfigureAwait(false);
        AfDemoLogger.Log("[registerListeners]", "result: ok");

        AfDemoLogger.Auto("--- Pre-start auto APIs complete ---");
    }

    static async Task StartAsync(AppsFlyerSdk sdk, Task sessionReady)
    {
        if (await Task.WhenAny(sessionReady, Task.Delay(SessionReadyTimeout)).ConfigureAwait(false) != sessionReady)
            AfDemoLogger.Log("[CALLBACK][onSessionReady]", "timed out; starting anyway");

        try
        {
            // ATT is never prompted: a non-interactive CI run cannot dismiss the dialog.
            await sdk.Start().WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
            AfDemoLogger.Log("[startSDK]", "result: SUCCESS");
        }
        catch (Exception ex)
        {
            AfDemoLogger.Log("[startSDK]", $"error: {ex.GetType().Name}: {ex.Message}");
            E2eStatus.Set("E2E-001", false);
            throw;
        }
    }

    static async Task PostStartAsync(AppsFlyerSdk sdk)
    {
        AfDemoLogger.Log("[getSDKVersion]", $"result: {await sdk.GetSdkVersion().ConfigureAwait(false)}");
        AfDemoLogger.Log("[getAppsFlyerUID]", $"result: {await sdk.GetAppsFlyerUID().ConfigureAwait(false)}");

        // E2E-001 / SMOKE-001: three standard events after successful start.
        try
        {
            await sdk.LogEvent("af_demo_launch", new Dictionary<string, object?> { ["af_source"] = "qa_auto_run" }).ConfigureAwait(false);
            AfDemoLogger.Log("[logEvent(af_demo_launch)]", "result: sent");

            await sdk.LogEvent("af_purchase", new Dictionary<string, object?>
            {
                ["af_revenue"] = 9.99,
                ["af_currency"] = IdentityCurrency,
                ["af_content_id"] = "sku_qa_1",
            }).ConfigureAwait(false);
            AfDemoLogger.Log("[logEvent: af_purchase sent]", "result: ok");

            await sdk.LogEvent("af_content_view", new Dictionary<string, object?> { ["af_content_id"] = "sku_qa_1" }).ConfigureAwait(false);
            AfDemoLogger.Log("[logEvent: af_content_view sent]", "result: ok");
            E2eStatus.Set("E2E-001", true);
        }
        catch (Exception ex)
        {
            AfDemoLogger.Log("[logEvent]", $"error: {ex.GetType().Name}: {ex.Message}");
            E2eStatus.Set("E2E-001", false);
        }

        // E2E-004: custom event with string, number, and nested-map parameters.
        var customParams = new Dictionary<string, object?>
        {
            ["af_revenue"] = 19.5,
            ["af_currency"] = "USD",
            ["af_order_id"] = "qa-order-001",
            ["metadata"] = new Dictionary<string, object?> { ["channel"] = "qa", ["attempt"] = 1 },
        };
        try
        {
            await sdk.LogEvent("af_qa_custom_purchase", customParams).ConfigureAwait(false);
            AfDemoLogger.Log("[logEvent]", $"name=af_qa_custom_purchase params={JsonSerializer.Serialize(customParams)}");
            E2eStatus.Set("E2E-004", true);
        }
        catch (Exception ex)
        {
            AfDemoLogger.Log("[logEvent]", $"error: {ex.GetType().Name}: {ex.Message}");
            E2eStatus.Set("E2E-004", false);
        }

        // E2E-005: re-apply identity setters after start, then an event that carries them.
        try
        {
            await sdk.SetCurrencyCode(IdentityCurrency).ConfigureAwait(false);
            await sdk.SetCustomerUserId(IdentityUserId).ConfigureAwait(false);
            await sdk.SetAdditionalData(IdentityData).ConfigureAwait(false);
            AfDemoLogger.Log("[identity]", $"customer_user_id: {IdentityUserId} currency: {IdentityCurrency}");

            await sdk.LogEvent("af_qa_identity_check", new Dictionary<string, object?>
            {
                ["customer_user_id"] = IdentityUserId,
                ["tenant"] = "qa_eu",
                ["experiment"] = "rc_pipeline_v1",
            }, awaitResponse: true).ConfigureAwait(false);
            AfDemoLogger.Log("[logEvent(af_qa_identity_check)]", "result: sent");
            E2eStatus.Set("E2E-005", true);
        }
        catch (Exception ex)
        {
            AfDemoLogger.Log("[identity]", $"error: {ex.GetType().Name}: {ex.Message}");
            E2eStatus.Set("E2E-005", false);
        }

        await ConsentToggleAsync(sdk).ConfigureAwait(false);

        AfDemoLogger.Auto("--- Post-start auto APIs complete ---");

        await ReplayLaunchDeepLinkAsync(sdk).ConfigureAwait(false);
    }

    // E2E-006: stop(true) suppresses events; stop(false) resumes them.
    static async Task ConsentToggleAsync(AppsFlyerSdk sdk)
    {
        try
        {
            await sdk.Stop(true).ConfigureAwait(false);
            var stoppedAfterTrue = await sdk.IsStopped().ConfigureAwait(false);
            AfDemoLogger.Log("[stop]", $"result: {stoppedAfterTrue.ToString().ToLowerInvariant()}");
            // awaitResponse synchronizes on the native SDK task rejecting while stopped (Android queues
            // the INAPP task even while stopped and checks isStopped() when the task executes).
            var suppressedOk = await LogSuppressedEventAsync(sdk).ConfigureAwait(false);

            await sdk.Stop(false).ConfigureAwait(false);
            var stoppedAfterFalse = await sdk.IsStopped().ConfigureAwait(false);
            AfDemoLogger.Log("[stop]", $"result: {stoppedAfterFalse.ToString().ToLowerInvariant()}");
            await sdk.LogEvent("af_qa_resumed", new Dictionary<string, object?>(), awaitResponse: true).ConfigureAwait(false);
            AfDemoLogger.Log("[logEvent(af_qa_resumed)]", "result: sent");
            E2eStatus.Set("E2E-006", stoppedAfterTrue && suppressedOk && !stoppedAfterFalse);
        }
        catch (Exception ex)
        {
            AfDemoLogger.Log("[stop]", $"error: {ex.GetType().Name}: {ex.Message}");
            E2eStatus.Set("E2E-006", false);
        }
    }

    static async Task<bool> LogSuppressedEventAsync(AppsFlyerSdk sdk)
    {
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await sdk.LogEvent("af_qa_suppressed", new Dictionary<string, object?>(), awaitResponse: true, cancellationToken: cts.Token)
                .ConfigureAwait(false);
            AfDemoLogger.Log("[logEvent(af_qa_suppressed)]", "result: false (sent while stopped)");
            return false;
        }
        catch (AppsFlyerException ex) when (IsStopTrackingError(ex))
        {
            AfDemoLogger.Log("[logEvent(af_qa_suppressed)]", $"result: true (suppressed) code={ex.Code} msg={ex.Message}");
            return true;
        }
        catch (AppsFlyerException ex)
        {
            AfDemoLogger.Log("[logEvent(af_qa_suppressed)]", $"error: kind={ex.Kind} code={ex.Code} msg={ex.Message}");
            return false;
        }
        catch (OperationCanceledException)
        {
            AfDemoLogger.Log("[logEvent(af_qa_suppressed)]", "error: timed out waiting for native response");
            return false;
        }
    }

    // The repo defines no stop-tracking error code; only an Sdk-kind error mentioning "stop" counts as suppression.
    static bool IsStopTrackingError(AppsFlyerException ex) =>
        ex.Kind == AppsFlyerExceptionKind.Sdk
        && ex.Message.Contains("stop", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// iOS only. <c>simctl launch … -deepLinkURL &lt;url&gt;</c> avoids the simulator's "Open in app?" prompt;
    /// NSUserDefaults exposes that argument, and we feed it to the SDK like a real custom-scheme open.
    /// Android receives the VIEW intent natively through the plugin's lifecycle hooks.
    /// </summary>
    static async Task ReplayLaunchDeepLinkAsync(AppsFlyerSdk sdk)
    {
#if IOS
        var url = NSUserDefaults.StandardUserDefaults.StringForKey("deepLinkURL");
        if (string.IsNullOrEmpty(url))
            return;

        AfDemoLogger.Log("[deepLinkURL]", $"replay {url}");
        await sdk.PerformDeepLinking(url).ConfigureAwait(false);
#else
        await Task.CompletedTask.ConfigureAwait(false);
#endif
    }

    static void LogDeepLink(DeepLink link)
    {
        var status = link.Status switch
        {
            DeepLinkStatus.Found => "Status.FOUND",
            DeepLinkStatus.NotFound => "Status.NOT_FOUND",
            DeepLinkStatus.Failure => "Status.FAILURE",
            _ => $"Status.{link.Status}",
        };

        var parts = new List<string> { $"status={status}" };
        if (link.ClickEvent is { } click)
        {
            parts.Add($"deepLinkValue={Read(click, "deep_link_value")}");
            parts.Add($"is_deferred: {Read(click, "is_deferred").ToLowerInvariant()}");
            parts.Add($"deep_link_sub1: {Read(click, "deep_link_sub1")}");
            parts.Add($"clickEvent={JsonSerializer.Serialize(click)}");
        }

        if (link.Error is { Length: > 0 } error)
            parts.Add($"error={error}");

        AfDemoLogger.Log("[CALLBACK][onDeepLinking]", string.Join(" ", parts));

        // al: plan URLs use deep_link_value=qa_deeplink_bg|fg (both non-deferred); never Fail if missing
        if (link.ClickEvent is { } clickEvent)
        {
            var value = Read(clickEvent, "deep_link_value");
            if (value.Contains("qa_deeplink_bg", StringComparison.Ordinal))
            {
                E2eStatus.SetPhase("Phase 2 — Background deep link");
                E2eStatus.Set("E2E-002", true);
            }
            else if (value.Contains("qa_deeplink_fg", StringComparison.Ordinal))
            {
                E2eStatus.SetPhase("Phase 3 — Foreground deep link");
                E2eStatus.Set("E2E-003", true);
            }
        }
    }

    static bool LaunchedWithDeepLink()
    {
#if IOS
        return !string.IsNullOrEmpty(NSUserDefaults.StandardUserDefaults.StringForKey("deepLinkURL"));
#else
        return false;
#endif
    }

    static string Read(IReadOnlyDictionary<string, JsonElement> data, string key) =>
        data.TryGetValue(key, out var value)
            ? value.ValueKind == JsonValueKind.String ? value.GetString() ?? string.Empty : value.ToString()
            : string.Empty;

    // AF_* env for CI; SampleEnv (generated from repo-root .env) for local runs.
    static string ResolveDevKey() =>
        Environment.GetEnvironmentVariable("AF_DEV_KEY") is { Length: > 0 } key ? key : SampleEnv.DevKey;

#if IOS
    static string ResolveAppleAppId() =>
        Environment.GetEnvironmentVariable("AF_APPLE_APP_ID") is { Length: > 0 } id ? id : SampleEnv.AppleAppId;
#endif
}

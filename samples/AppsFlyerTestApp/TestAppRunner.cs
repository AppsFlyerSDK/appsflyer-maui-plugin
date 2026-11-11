namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

/// <summary>
/// Cross-platform acceptance: UseAppsFlyer → RegisterDeepLinkListener → Init → SetDebug /
/// RegisterConversionListener / RegisterSessionReadyListener → Start (SessionReady) → LogEvent.
/// </summary>
internal static class TestAppRunner
{
    static int _running;
    static Action<string>? _onLog;
    static Action<string>? _onConversion;

    public static async Task RunAsync(Action<string>? onLog = null, Action<string>? onConversion = null)
    {
        if (Interlocked.CompareExchange(ref _running, 1, 0) != 0)
        {
            Log("already running; ignore");
            return;
        }

        _onLog = onLog;
        _onConversion = onConversion;
        try
        {
            var sdk = AppsFlyerSdk.Default;
            var sessionReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var conversionSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            void OnConversion(object? _, ConversionDataEventArgs e)
            {
                var payload = string.Join(", ", e.Data.Select(kv => $"{kv.Key}={kv.Value}"));
                Log($"conversion data → {payload}");
                _onConversion?.Invoke(payload);
                conversionSeen.TrySetResult();
            }

            void OnConversionFailed(object? _, ConversionDataFailedEventArgs e)
            {
                Log($"conversion failed → {e.Error ?? e.Message ?? "unknown"} code={e.Code}");
                conversionSeen.TrySetResult();
            }

            void OnDeepLink(object? _, DeepLinkEventArgs e) =>
                Log($"deep link → status={e.DeepLink.Status} error={e.DeepLink.Error}");

            async void OnSessionReady(object? _, SessionReadyEventArgs e)
            {
                sessionReady.TrySetResult();
                try
                {
                    await sdk.Start().ConfigureAwait(false);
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
                // Deep-link before Init (RN). Conversion/session listeners after Init completes —
                // iOS native throws if registerSessionReadyListener runs before keys are set.
                await sdk.RegisterDeepLinkListener().ConfigureAwait(false);
                Log("RegisterDeepLinkListener ok");

                await sdk.Init(SampleEnv.DevKey, SampleEnv.AppleAppId).ConfigureAwait(true);
                Log("Init ok");

                await sdk.SetDebug(true).ConfigureAwait(false);
                await sdk.RegisterConversionListener().ConfigureAwait(false);
                await sdk.RegisterSessionReadyListener().ConfigureAwait(false);
                Log("listeners ok");

                var readyCompleted = await Task.WhenAny(sessionReady.Task, Task.Delay(TimeSpan.FromSeconds(15)))
                    .ConfigureAwait(false);
                if (readyCompleted != sessionReady.Task)
                {
                    Log("SessionReady timed out; calling Start explicitly");
                    await sdk.Start().ConfigureAwait(false);
                    started.TrySetResult();
                }
                else
                {
                    var startCompleted = await Task.WhenAny(started.Task, Task.Delay(TimeSpan.FromSeconds(10)))
                        .ConfigureAwait(false);
                    if (startCompleted != started.Task)
                        Log("Start from SessionReady timed out");
                }

                var version = await sdk.GetSdkVersion().ConfigureAwait(false);
                Log($"GetSdkVersion → {version}");

                await sdk.LogEvent(
                        "af_maui_acceptance",
                        new Dictionary<string, object?> { ["af_source"] = "acceptance" })
                    .ConfigureAwait(false);
                Log("LogEvent ok");

                var conversionDone = await Task.WhenAny(conversionSeen.Task, Task.Delay(TimeSpan.FromSeconds(20)))
                    .ConfigureAwait(false);
                if (conversionDone != conversionSeen.Task)
                    Log("conversion callback timed out");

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
        }
        finally
        {
            _onLog = null;
            _onConversion = null;
            Interlocked.Exchange(ref _running, 0);
        }
    }

    static void Log(string message)
    {
        var line = $"[testapp] {message}";
        Console.WriteLine(line);
#if ANDROID
        Android.Util.Log.Info("AFTestApp", line);
#endif
        _onLog?.Invoke(line);
    }
}

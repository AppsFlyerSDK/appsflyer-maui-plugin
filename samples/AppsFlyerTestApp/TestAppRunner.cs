using System.Text.Json;
using AppsFlyer.Maui.Core;

namespace AppsFlyer.Maui.Samples.AppsFlyerTestApp;

/// <summary>
/// Cross-platform Phase-1 gate: initialize → getSdkVersion → start → logEvent (+ native event wait).
/// Uses <see cref="RpcClient"/> via InternalsVisibleTo until a public facade ships.
/// </summary>
internal static class TestAppRunner
{
    static int _running;
    // al: shared static callbacks for RunAsync duration; race if two overlap (gated by _running)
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
            var nativeEventSeen = false;
            var client = new RpcClient(RpcTransportFactory.Create());

            client.EventReceived += json =>
            {
                nativeEventSeen = true;
                Log($"native event → C#: {json}");
                if (IsConversionPayload(json))
                    _onConversion?.Invoke(json);
            };

            // Schema: iOS RPC method is "initialize"; Android is "init".
            // Credentials from repo-root .env → SampleEnv.g.cs (GenerateSampleEnv.targets).
#if IOS
            var init = await client.SendAsync(
                "initialize",
                Params($"{{\"devKey\":\"{SampleEnv.DevKey}\",\"appId\":\"{SampleEnv.AppleAppId}\"}}")).ConfigureAwait(false);
#else
            var init = await client.SendAsync(
                "init",
                Params($"{{\"devKey\":\"{SampleEnv.DevKey}\"}}")).ConfigureAwait(false);
#endif
            Log($"init response: success={init.Result?.Success} message={init.Result?.Message} error={init.Error?.Code}");

            await client.SendAsync("isDebug", Params("""{"isDebug":true}""")).ConfigureAwait(false);

            var version = await client.SendAsync("getSdkVersion").ConfigureAwait(false);
            Log($"getSdkVersion response: success={version.Result?.Success} data={version.Result?.Data} message={version.Result?.Message}");

            await client.SendAsync("registerConversionListener", Params("""{"isEnabled":true}""")).ConfigureAwait(false);

            var start = await client.SendAsync("start").ConfigureAwait(false);
            Log($"start response: success={start.Result?.Success} message={start.Result?.Message}");

            var logEvent = await client.SendAsync(
                "logEvent",
                Params("""{"eventName":"af_maui_acceptance","eventValues":{"af_source":"acceptance"}}""")).ConfigureAwait(false);
            Log($"logEvent response: success={logEvent.Result?.Success} message={logEvent.Result?.Message}");

            // Wait briefly for conversion / deep-link callback on emulator/sim.
            await Task.Delay(TimeSpan.FromSeconds(8)).ConfigureAwait(false);

            if (nativeEventSeen)
                Log("ACCEPTANCE_OK native_event_seen=true");
            else
                Log("ACCEPTANCE_PARTIAL native_event_seen=false (logEvent/getSdkVersion may still be OK)");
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

    static bool IsConversionPayload(string json) =>
        json.Contains("onConversionDataSuccess", StringComparison.OrdinalIgnoreCase)
        || json.Contains("conversionData", StringComparison.OrdinalIgnoreCase)
        || json.Contains("af_status", StringComparison.OrdinalIgnoreCase);

    static JsonElement Params(string json) =>
        JsonSerializer.Deserialize(json, RpcJsonContext.Default.JsonElement);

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

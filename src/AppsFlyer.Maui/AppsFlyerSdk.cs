using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using AppsFlyer.Maui.Internal;
using Microsoft.Extensions.Logging;

namespace AppsFlyer.Maui;

/// <summary>Cross-platform AppsFlyer facade.</summary>
public sealed partial class AppsFlyerSdk
{
    private readonly RpcBridge _bridge;
    private readonly object _initGate = new();
    private readonly TaskCompletionSource _initialized = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task _lifecycleTail;
    private int _deferredLifecycleCalls;
    private bool _loggedLifecycleDeferral;
    private bool _loggedLifecycleDrop;
    internal const int MaxDeferredLifecycleCalls = 32;
    private Task? _initTask;
    private string? _initDevKey;
    private string? _initAppId;

    internal AppsFlyerSdk()
        : this(new RpcBridge())
    {
    }

    internal AppsFlyerSdk(RpcBridge bridge)
    {
        _bridge = bridge;
        _lifecycleTail = _initialized.Task;
        // Both platform facades are always constructed (never null); calls throw on the wrong OS.
#pragma warning disable CA1416
        Android = new AndroidApi(_bridge);
        iOS = new IosApi(_bridge);
#pragma warning restore CA1416
        _bridge.ConversionDataSuccess = e => Raise(_conversionDataReceived.HandlerOrBuffer(e), e);
        _bridge.ConversionDataFail = e => Raise(_conversionDataFailed.HandlerOrBuffer(e), e);
        _bridge.DeepLinkReceived = e => Raise(_deepLinkReceived.HandlerOrBuffer(e), e);
        _bridge.SessionReady = e => Raise(_sessionReady.HandlerOrBuffer(e), e);
    }

    public static AppsFlyerSdk Default { get; } = new();

    [SupportedOSPlatform("android")]
    public AndroidApi Android { get; }

    [SupportedOSPlatform("ios")]
    public IosApi iOS { get; }

    private readonly ReplayEvent<ConversionDataEventArgs> _conversionDataReceived = new();
    private readonly ReplayEvent<ConversionDataFailedEventArgs> _conversionDataFailed = new();
    private readonly ReplayEvent<DeepLinkEventArgs> _deepLinkReceived = new();
    private readonly ReplayEvent<SessionReadyEventArgs> _sessionReady = new();

    // Replays the last missed payload once to the first subscriber. Raised on the native callback thread; marshal to UI in the handler if needed.
    public event EventHandler<ConversionDataEventArgs>? ConversionDataReceived
    {
        add => Raise(value, _conversionDataReceived.Add(value));
        remove => _conversionDataReceived.Remove(value);
    }

    public event EventHandler<ConversionDataFailedEventArgs>? ConversionDataFailed
    {
        add => Raise(value, _conversionDataFailed.Add(value));
        remove => _conversionDataFailed.Remove(value);
    }

    public event EventHandler<DeepLinkEventArgs>? DeepLinkReceived
    {
        add => Raise(value, _deepLinkReceived.Add(value));
        remove => _deepLinkReceived.Remove(value);
    }

    public event EventHandler<SessionReadyEventArgs>? SessionReady
    {
        add => Raise(value, _sessionReady.Add(value));
        remove => _sessionReady.Remove(value);
    }

    internal RpcBridge Bridge => _bridge;

    /// <summary>
    /// Idempotent init. Retries after failure. Sends setPluginInfo then init.
    /// Does not register conversion / deep-link / session-ready listeners — call those explicitly.
    /// </summary>
    /// <remarks>
    /// Lifecycle RPCs (launch data, deep links) queued by <c>UseAppsFlyer()</c> run in call order only after the first
    /// successful Init. If Init is never called they never run; if it fails they keep waiting and a successful retry
    /// releases them. At most 32 are kept before init; later ones are dropped with a warning.
    /// </remarks>
    public Task Init(string devKey, string? appId = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(devKey);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);

        lock (_initGate)
        {
            if (_initTask is { IsFaulted: false, IsCanceled: false })
            {
                if (_initDevKey != devKey || _initAppId != appId)
                {
                    throw new InvalidOperationException(
                        "Init was already called with a different devKey or appId; the first Init wins.");
                }
            }
            else
            {
                _initTask = InitCoreAsync(devKey, appId);
            }

            return _initTask.WaitAsync(cancellationToken);
        }
    }

    private async Task InitCoreAsync(string devKey, string? appId)
    {
        _initDevKey = devKey;
        _initAppId = appId;

        if (RpcBridge.CurrentPlatform == "ios" && string.IsNullOrWhiteSpace(appId))
            throw new InvalidOperationException("appId is required on iOS.");

        await SetPluginInfo("xamarin", ResolvePluginVersion()).ConfigureAwait(false);

        var initParams = RpcJson.Object(
            ("devKey", devKey),
            ("appId", RpcBridge.CurrentPlatform == "ios" ? appId : null));

        await _bridge.InvokeAsync("init", initParams).ConfigureAwait(false);
        _initialized.TrySetResult();
    }

    /// <summary>
    /// Runs lifecycle RPCs in call order, none before the first successful <see cref="Init"/>;
    /// native drops launch / deep-link data that arrives before init.
    /// Calls made before init succeeds are deferred (up to <see cref="MaxDeferredLifecycleCalls"/>; later ones are
    /// dropped). A failed <see cref="Init"/> leaves them waiting, and a successful retry releases them.
    /// </summary>
    internal Task RunAfterInit(Func<Task> action)
    {
        Task previous;
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var logDeferral = false;
        var logDrop = false;
        var drop = false;

        // Only the tail swap runs under the lock; caller code and logging never do.
        lock (_initGate)
        {
            if (!_initialized.Task.IsCompleted)
            {
                if (_deferredLifecycleCalls >= MaxDeferredLifecycleCalls)
                {
                    drop = true;
                    logDrop = !_loggedLifecycleDrop;
                    _loggedLifecycleDrop = true;
                }
                else
                {
                    _deferredLifecycleCalls++;
                    logDeferral = !_loggedLifecycleDeferral;
                    _loggedLifecycleDeferral = true;
                }
            }

            previous = _lifecycleTail;
            if (!drop)
                _lifecycleTail = done.Task;
        }

        if (drop)
        {
            if (logDrop)
            {
                _bridge.Logger.LogWarning(
                    "AppsFlyer dropped a lifecycle RPC: {Max} are already waiting for Init to succeed",
                    MaxDeferredLifecycleCalls);
            }
            return Task.CompletedTask;
        }

        if (logDeferral)
            _bridge.Logger.LogWarning("AppsFlyer lifecycle RPCs are deferred until Init succeeds");

        return RunAndSignal(previous, action, done);

        static async Task RunAndSignal(Task previous, Func<Task> action, TaskCompletionSource done)
        {
            try
            {
                await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                await action().ConfigureAwait(false);
            }
            finally
            {
                // The tail never faults, so one failed action cannot block the next.
                done.TrySetResult();
            }
        }
    }

    public async Task<string?> GenerateInviteLink(
        InviteLinkOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var parameters = RpcJson.Object(
            ("channel", options.Channel),
            ("campaign", options.Campaign),
            ("referrerName", options.ReferrerName),
            ("referrerImageUrl", options.ReferrerImageUrl),
            ("baseDeepLink", options.BaseDeepLink),
            ("brandDomain", options.BrandDomain),
            ("userParams", options.UserParams),
            ("referrerCustomerId", options.CustomerId));

        var map = RpcJson.Object(
            ("parameters", parameters),
            ("awaitResponse", true));

        var envelope = await _bridge.InvokeAsync("generateInviteLink", map, cancellationToken).ConfigureAwait(false);
        return RpcBridge.ReadString(envelope);
    }

    public Task SetConsentData(ConsentData consent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consent);
        return _bridge.InvokeAsync(
            "setConsentData",
            RpcJson.Object(
                ("isUserSubjectToGDPR", consent.IsUserSubjectToGdpr),
                ("hasConsentForDataUsage", consent.HasConsentForDataUsage),
                ("hasConsentForAdsPersonalization", consent.HasConsentForAdsPersonalization),
                ("hasConsentForAdStorage", consent.HasConsentForAdStorage)),
            cancellationToken);
    }

    public Task SetDisableAdvertisingIdentifiers(bool disable, CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync("setDisableAdvertisingIdentifiers", RpcJson.Object(("disable", disable)), cancellationToken);

    public Task UpdateUninstallToken(string token, CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync("updateServerUninstallToken", RpcJson.Object(("token", token)), cancellationToken);

    public async Task<JsonElement> ValidateAndLogInAppPurchase(
        PurchaseDetails purchase,
        IReadOnlyDictionary<string, string>? additionalParameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        // publicApi shape; RpcResolver flattens per-platform (+ purchaseType transforms)
        var envelope = await _bridge.InvokeAsync(
                "validateAndLogInAppPurchase",
                RpcJson.Object(
                    ("purchase", RpcJson.Object(
                        ("purchaseType", purchase.PurchaseType),
                        ("productId", purchase.ProductId),
                        ("purchaseToken", purchase.PurchaseToken),
                        ("transactionId", purchase.TransactionId))),
                    ("additionalParameters", additionalParameters)),
                cancellationToken)
            .ConfigureAwait(false);
        return envelope.Result?.Data ?? default;
    }

    // al: native callback thread (RN-style); apps marshal to UI — avoids ANR from main-thread handler work
    // App handler exceptions must not reach the native callback thread.
    private void Raise<T>(EventHandler<T>? handler, T? args)
        where T : EventArgs
    {
        if (handler is null || args is null)
            return;

        foreach (EventHandler<T> subscriber in handler.GetInvocationList())
        {
            try
            {
                subscriber(this, args);
            }
            catch (Exception ex)
            {
                // Never log payload values.
                _bridge.Logger.LogError(ex, "AppsFlyer {EventArgs} handler threw", typeof(T).Name);
            }
        }
    }

    private static string ResolvePluginVersion() =>
        typeof(AppsFlyerSdk).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(AppsFlyerSdk).Assembly.GetName().Version?.ToString()
        ?? "0.0.0";

    private sealed class ReplayEvent<T>
        where T : EventArgs
    {
        private readonly object _gate = new();
        private EventHandler<T>? _handler;
        private T? _missed;

        /// <summary>Subscribes and returns the missed payload if this is the first subscriber.</summary>
        public T? Add(EventHandler<T>? value)
        {
            if (value is null)
                return null;

            lock (_gate)
            {
                var first = _handler is null;
                _handler += value;
                if (!first)
                    return null;

                var missed = _missed;
                _missed = null;
                return missed;
            }
        }

        public void Remove(EventHandler<T>? value)
        {
            lock (_gate)
                _handler -= value;
        }

        /// <summary>Returns the current handlers, or keeps <paramref name="args"/> for replay when there are none.</summary>
        public EventHandler<T>? HandlerOrBuffer(T args)
        {
            lock (_gate)
            {
                if (_handler is null)
                    _missed = args;
                return _handler;
            }
        }
    }
}

/// <summary>Android-only AppsFlyer APIs.</summary>
[SupportedOSPlatform("android")]
public sealed partial class AndroidApi
{
    private readonly RpcBridge _bridge;

    internal AndroidApi(RpcBridge bridge) => _bridge = bridge;
}

/// <summary>iOS-only AppsFlyer APIs.</summary>
[SupportedOSPlatform("ios")]
public sealed partial class IosApi
{
    private readonly RpcBridge _bridge;

    internal IosApi(RpcBridge bridge) => _bridge = bridge;
}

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
    private Task? _initTask;

    internal AppsFlyerSdk()
        : this(new RpcBridge())
    {
    }

    internal AppsFlyerSdk(RpcBridge bridge)
    {
        _bridge = bridge;
        // Both platform facades are always constructed (never null); calls throw on the wrong OS.
#pragma warning disable CA1416
        Android = new AndroidApi(_bridge);
        iOS = new IosApi(_bridge);
#pragma warning restore CA1416
        WireEvents();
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

    // The four events below replay the last payload that fired with no subscriber, once, to the first subscriber.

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

    /// <summary>When set, C# events are raised through this dispatcher.</summary>
    internal Action<Action>? MainThreadDispatcher { get; set; }

    /// <summary>
    /// Idempotent init. Retries after failure. Sends setPluginInfo then init.
    /// Does not register conversion / deep-link / session-ready listeners — call those explicitly.
    /// </summary>
    public Task Init(string devKey, string? appId = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(devKey);
        if (cancellationToken.IsCancellationRequested)
            return Task.FromCanceled(cancellationToken);

        lock (_initGate)
        {
            if (_initTask is not { IsFaulted: false, IsCanceled: false })
                _initTask = InitCoreAsync(devKey, appId, CancellationToken.None);

            return _initTask.WaitAsync(cancellationToken);
        }
    }

    private async Task InitCoreAsync(string devKey, string? appId, CancellationToken cancellationToken)
    {
        if (RpcBridge.CurrentPlatform == "ios" && string.IsNullOrWhiteSpace(appId))
            throw new InvalidOperationException("appId is required on iOS.");

        await SetPluginInfo("xamarin", ResolvePluginVersion(), cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var initParams = RpcJson.Object(
            ("devKey", devKey),
            ("appId", RpcBridge.CurrentPlatform == "ios" ? appId : null));

        await _bridge.InvokeAsync("init", initParams, cancellationToken).ConfigureAwait(false);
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
            ("awaitResponse", RpcBridge.CurrentPlatform == "android" ? true : null));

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

    private void WireEvents()
    {
        _bridge.ConversionDataSuccess = e => Raise(_conversionDataReceived.HandlerOrBuffer(e), e);
        _bridge.ConversionDataFail = e => Raise(_conversionDataFailed.HandlerOrBuffer(e), e);
        _bridge.DeepLinkReceived = e => Raise(_deepLinkReceived.HandlerOrBuffer(e), e);
        _bridge.SessionReady = e => Raise(_sessionReady.HandlerOrBuffer(e), e);
    }

    private void Raise<T>(EventHandler<T>? handler, T? args)
        where T : EventArgs
    {
        if (handler is null || args is null)
            return;

        if (MainThreadDispatcher is { } dispatch)
            dispatch(() => InvokeEach(handler, args));
        else
            InvokeEach(handler, args);
    }

    // App handler exceptions must not reach the native callback thread or the main thread.
    private void InvokeEach<T>(EventHandler<T> handler, T args)
        where T : EventArgs
    {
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
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion.Split('+')[0];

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

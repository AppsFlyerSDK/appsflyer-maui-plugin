using System.Reflection;
using System.Runtime.Versioning;
using System.Text.Json;
using AppsFlyer.Maui.Core;
using AppsFlyer.Maui.Internal;
using Microsoft.Extensions.Logging;

namespace AppsFlyer.Maui;

/// <summary>Cross-platform AppsFlyer facade (50 shared schema methods).</summary>
public sealed partial class AppsFlyerSdk
{
    private readonly RpcBridge _bridge;
    private readonly object _initGate = new();
    private Task? _initTask;
    private Action<Action>? _mainThreadDispatcher;

    public AppsFlyerSdk()
    {
        _bridge = new RpcBridge();
        // Both platform facades are always constructed (never null); calls throw on the wrong OS.
#pragma warning disable CA1416
        Android = new AndroidApi(_bridge);
        iOS = new IosApi(_bridge);
#pragma warning restore CA1416
        WireEvents();
    }

    public static AppsFlyerSdk Default { get; } = new();

    public static bool IsSupported =>
#if ANDROID || IOS
        true;
#else
        OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();
#endif

    [SupportedOSPlatform("android")]
    public AndroidApi Android { get; }

    [SupportedOSPlatform("ios")]
    public IosApi iOS { get; }

    public event EventHandler<ConversionDataEventArgs>? ConversionDataReceived;

    public event EventHandler<ConversionDataFailedEventArgs>? ConversionDataFailed;

    public event EventHandler<DeepLinkEventArgs>? DeepLinkReceived;

    public event EventHandler<SessionReadyEventArgs>? SessionReady;

    internal RpcBridge Bridge => _bridge;

    /// <summary>
    /// Optional host wiring for logger and main-thread event dispatch.
    /// When <paramref name="mainThreadDispatcher"/> is set, C# events are raised on that thread.
    /// </summary>
    internal void Configure(
        ILogger<AppsFlyerSdk>? logger = null,
        Action<Action>? mainThreadDispatcher = null)
    {
        if (logger is not null)
            _bridge.Logger = logger;
        if (mainThreadDispatcher is not null)
            _mainThreadDispatcher = mainThreadDispatcher;
    }

    /// <summary>
    /// Idempotent init. Retries after failure. Sends setPluginInfo then init.
    /// Does not register conversion / deep-link / session-ready listeners — call those explicitly.
    /// </summary>
    public Task Init(string devKey, string? appId = null, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(devKey);

        lock (_initGate)
        {
            if (_initTask is { IsCompletedSuccessfully: true })
                return _initTask;
            if (_initTask is { IsCompleted: false })
                return _initTask;

            _initTask = InitCoreAsync(devKey, appId, cancellationToken);
            return _initTask;
        }
    }

    private async Task InitCoreAsync(string devKey, string? appId, CancellationToken cancellationToken)
    {
        if (RpcBridge.CurrentPlatform == "ios" && string.IsNullOrWhiteSpace(appId))
            throw new InvalidOperationException("appId is required on iOS.");

        try
        {
            await SetPluginInfo(cancellationToken).ConfigureAwait(false);

            var initParams = new Dictionary<string, object?> { ["devKey"] = devKey };
            if (RpcBridge.CurrentPlatform == "ios")
                initParams["appId"] = appId;

            await _bridge.InvokeAsync("init", initParams, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            lock (_initGate)
                _initTask = null;
            throw;
        }
    }

    internal Task SetPluginInfo(CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync(
            "setPluginInfo",
            new { plugin = "xamarin", pluginVersion = ResolvePluginVersion() },
            cancellationToken);

    public Task RegisterConversionListener(CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync("registerConversionListener", cancellationToken: cancellationToken);

    public Task RegisterDeepLinkListener(CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync("registerDeepLinkListener", cancellationToken: cancellationToken);

    public Task RegisterSessionReadyListener(CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync("registerSessionReadyListener", cancellationToken: cancellationToken);

    public async Task<string?> GenerateInviteLink(
        InviteLinkOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var parameters = new Dictionary<string, object?>();
        if (options.Channel is not null) parameters["channel"] = options.Channel;
        if (options.Campaign is not null) parameters["campaign"] = options.Campaign;
        if (options.ReferrerName is not null) parameters["referrerName"] = options.ReferrerName;
        if (options.ReferrerImageUrl is not null) parameters["referrerImageUrl"] = options.ReferrerImageUrl;
        if (options.BaseDeepLink is not null) parameters["baseDeepLink"] = options.BaseDeepLink;
        if (options.BrandDomain is not null) parameters["brandDomain"] = options.BrandDomain;
        if (options.UserParams is not null) parameters["userParams"] = options.UserParams;
        if (options.CustomerId is not null) parameters["referrerCustomerId"] = options.CustomerId;

        var map = new Dictionary<string, object?> { ["parameters"] = parameters };
        if (RpcBridge.CurrentPlatform == "android")
            map["awaitResponse"] = true;

        var envelope = await _bridge.InvokeAsync("generateInviteLink", map, cancellationToken).ConfigureAwait(false);
        return RpcBridge.ReadString(envelope);
    }

    public Task SetConsentData(ConsentData consent, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(consent);
        return _bridge.InvokeAsync(
            "setConsentData",
            new
            {
                isUserSubjectToGDPR = consent.IsUserSubjectToGdpr,
                hasConsentForDataUsage = consent.HasConsentForDataUsage,
                hasConsentForAdsPersonalization = consent.HasConsentForAdsPersonalization,
                hasConsentForAdStorage = consent.HasConsentForAdStorage,
            },
            cancellationToken);
    }

    public Task SetDisableAdvertisingIdentifiers(bool disable, CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync("setDisableAdvertisingIdentifiers", new { disable }, cancellationToken);

    public Task UpdateUninstallToken(string token, CancellationToken cancellationToken = default) =>
        _bridge.InvokeAsync("updateServerUninstallToken", new { token }, cancellationToken);

    public async Task<JsonElement> ValidateAndLogInAppPurchase(
        PurchaseDetails purchase,
        IReadOnlyDictionary<string, string>? additionalParameters = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        // publicApi shape; RpcResolver flattens per-platform (+ purchaseType transforms)
        var envelope = await _bridge.InvokeAsync(
                "validateAndLogInAppPurchase",
                new
                {
                    purchase = new
                    {
                        purchaseType = purchase.PurchaseType,
                        productId = purchase.ProductId,
                        purchaseToken = purchase.PurchaseToken,
                        transactionId = purchase.TransactionId,
                    },
                    additionalParameters,
                },
                cancellationToken)
            .ConfigureAwait(false);
        return envelope.Result?.Data ?? default;
    }

    private void WireEvents()
    {
        _bridge.Router.ConversionDataSuccess = e => Raise(ConversionDataReceived, e);
        _bridge.Router.ConversionDataFail = e => Raise(ConversionDataFailed, e);
        _bridge.Router.DeepLinkReceived = e => Raise(DeepLinkReceived, e);
        _bridge.Router.SessionReady = e => Raise(SessionReady, e);
    }

    private void Raise<T>(EventHandler<T>? handler, T args)
        where T : EventArgs
    {
        if (handler is null)
            return;

        if (_mainThreadDispatcher is not null)
        {
            _mainThreadDispatcher(() => handler(this, args));
            return;
        }

        handler(this, args);
    }

    private static string ResolvePluginVersion()
    {
        var informational = typeof(AppsFlyerSdk).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        if (!string.IsNullOrEmpty(informational))
        {
            var plus = informational.IndexOf('+', StringComparison.Ordinal);
            return plus >= 0 ? informational[..plus] : informational;
        }

        return typeof(AppsFlyerSdk).Assembly.GetName().Version?.ToString(3) ?? "7.0.4-preview";
    }
}

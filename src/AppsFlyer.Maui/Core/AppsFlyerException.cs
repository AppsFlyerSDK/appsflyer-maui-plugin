namespace AppsFlyer.Maui;

/// <summary>
/// Single exception type for RPC failures (D12). Check <see cref="Kind"/> and <see cref="Code"/>.
/// </summary>
public sealed class AppsFlyerException : Exception
{
    public AppsFlyerException(AppsFlyerExceptionKind kind, int? code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Kind = kind;
        Code = code;
    }

    public AppsFlyerExceptionKind Kind { get; }

    public int? Code { get; }
}

public enum AppsFlyerExceptionKind
{
    Protocol,
    Sdk,
}

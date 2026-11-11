using System.Text.Json;

namespace AppsFlyer.Maui;

public sealed class ConversionDataEventArgs : EventArgs
{
    public ConversionDataEventArgs(IReadOnlyDictionary<string, JsonElement> data)
    {
        Data = data ?? throw new ArgumentNullException(nameof(data));
    }

    public IReadOnlyDictionary<string, JsonElement> Data { get; }
}

public sealed class ConversionDataFailedEventArgs : EventArgs
{
    public ConversionDataFailedEventArgs(string? error, string? message, int? code)
    {
        Error = error;
        Message = message;
        Code = code;
    }

    public string? Error { get; }

    public string? Message { get; }

    public int? Code { get; }
}

public sealed class DeepLinkEventArgs : EventArgs
{
    public DeepLinkEventArgs(DeepLink deepLink)
    {
        DeepLink = deepLink ?? throw new ArgumentNullException(nameof(deepLink));
    }

    public DeepLink DeepLink { get; }
}

public sealed class SessionReadyEventArgs : EventArgs
{
    public static new SessionReadyEventArgs Empty { get; } = new();
}

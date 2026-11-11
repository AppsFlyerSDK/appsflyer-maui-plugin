namespace AppsFlyer.Maui;

public sealed class ConsentData
{
    public ConsentData(
        bool isUserSubjectToGdpr,
        bool? hasConsentForDataUsage = null,
        bool? hasConsentForAdsPersonalization = null,
        bool? hasConsentForAdStorage = null)
    {
        IsUserSubjectToGdpr = isUserSubjectToGdpr;
        HasConsentForDataUsage = hasConsentForDataUsage;
        HasConsentForAdsPersonalization = hasConsentForAdsPersonalization;
        HasConsentForAdStorage = hasConsentForAdStorage;
    }

    public bool IsUserSubjectToGdpr { get; }

    public bool? HasConsentForDataUsage { get; }

    public bool? HasConsentForAdsPersonalization { get; }

    public bool? HasConsentForAdStorage { get; }
}

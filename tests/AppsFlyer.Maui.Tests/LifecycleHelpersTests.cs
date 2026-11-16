using Xunit;

namespace AppsFlyer.Maui.Tests;

public sealed class LifecycleHelpersTests
{
    [Theory]
    [InlineData("com.app.Main", "com.app.Main", true)]
    [InlineData("com.app.Main", "com.app.Other", false)]
    [InlineData(null, "com.app.Main", false)]
    [InlineData("com.app.Main", null, false)]
    [InlineData(null, null, false)]
    public void IsLauncherComponent_match_mismatch_and_nulls(string? launcher, string? activity, bool expected) =>
        Assert.Equal(expected, MauiAppBuilderExtensions.IsLauncherComponent(launcher, activity));

    [Theory]
    [InlineData("https://appsflyer.com", true)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void ShouldForwardUrl_non_empty_only(string? url, bool expected) =>
        Assert.Equal(expected, MauiAppBuilderExtensions.ShouldForwardUrl(url));
}

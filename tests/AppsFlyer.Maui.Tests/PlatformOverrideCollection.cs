using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>
/// Serializes tests that mutate <c>RpcBridge.PlatformOverride</c> so parallel runs cannot race.
/// </summary>
[CollectionDefinition(Name)]
public sealed class PlatformOverrideCollection
{
    public const string Name = "PlatformOverride";
}

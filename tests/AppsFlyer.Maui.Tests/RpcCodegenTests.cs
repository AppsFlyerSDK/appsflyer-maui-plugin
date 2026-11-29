using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using AppsFlyer.Maui.Generated;
using AppsFlyer.Maui.RpcCodegen;
using Xunit;

namespace AppsFlyer.Maui.Tests;

/// <summary>
/// RpcCodegen against a temp copy of the schema: real-schema output, how new entries are generated,
/// and schema input that must fail loudly (naming the method and key) without writing anything.
/// </summary>
public sealed class RpcCodegenTests
{
    private const int Count = Program.ExpectedMethodCount;
    private const string NewName = "setAttributionWindow";
    private const string Sdk = "AppsFlyerSdk.Rpc.g.cs";
    private const string Android = "AndroidApi.Rpc.g.cs";
    private const string Ios = "IosApi.Rpc.g.cs";
    private const string Map = "RpcMap.g.cs";
    private const string Exposed = "ExposedRpcMethods.g.cs";
    private static readonly string[] FacadeFiles = [Sdk, Android, Ios];
    private static readonly string[] GeneratedFiles = [Android, Sdk, Exposed, Ios, Map];

    [Fact]
    public void OutputIsDeterministicAcrossRunsAndMethodOrder()
    {
        using var h = new RpcCodegenHarness();
        var baseline = h.Run(Count);
        Assert.Equal(GeneratedFiles, baseline.Keys.Order(StringComparer.Ordinal));

        Assert.Equal(baseline, h.Run(Count));

        Reorder(h, methods => methods.AsEnumerable().Reverse());
        Assert.Equal(baseline, h.Run(Count));

        var rng = new Random(42);
        Reorder(h, methods => methods.OrderBy(_ => rng.Next()));
        Assert.Equal(baseline, h.Run(Count));
    }

    [Fact]
    public void OutputMatchesCommittedGeneratedFilesByteForByte()
    {
        using var h = new RpcCodegenHarness();
        h.Run(Count);
        var committedDir = Path.Combine(RpcCodegenHarness.RepoRoot, "src", "AppsFlyer.Maui", "Generated");

        foreach (var file in GeneratedFiles)
        {
            Assert.True(
                File.ReadAllBytes(Path.Combine(committedDir, file)).AsSpan()
                    .SequenceEqual(File.ReadAllBytes(Path.Combine(h.GeneratedDir, file))),
                $"{file} differs from the committed copy");
        }
    }

    [Fact]
    public void OverrideTablesAreApplied()
    {
        using var h = new RpcCodegenHarness();
        var facades = Facades(h.Run(Count));
        string Signature(string rpc) => facades.Single(f => f.Rpc == rpc).Signature;

        Assert.StartsWith("public Task SetDebug(bool enabled,", Signature("enableDebug"));
        Assert.DoesNotContain(facades, f => f.Signature.Contains(" EnableDebug(", StringComparison.Ordinal));
        Assert.StartsWith("public Task SetDeepLinkTimeout(long timeout,", Signature("setDeepLinkTimeout"));
        Assert.StartsWith("public Task Stop(bool shouldStop = true,", Signature("stop"));
    }

    [Fact]
    public void ExclusionListsHold()
    {
        using var h = new RpcCodegenHarness();
        var facades = Facades(h.Run(Count));
        var schemaNames = h.Methods.Select(m => (string)m!["name"]!).ToHashSet(StringComparer.Ordinal);
        var generatedRpc = facades.Select(f => f.Rpc).ToHashSet(StringComparer.Ordinal);

        Assert.Equal(facades.Count, generatedRpc.Count);
        Assert.Subset(schemaNames, NotExposedRpcMethods.All.ToHashSet(StringComparer.Ordinal));
        Assert.DoesNotContain(facades, f => Program.HandExposed.ContainsKey(f.Rpc));
        Assert.Equal(
            Program.HandExposed.Keys.Order(StringComparer.Ordinal),
            ExposedRpcMethods.All.Keys.Except(generatedRpc).Order(StringComparer.Ordinal));
        Assert.All(facades, f => Assert.Equal(f.Target, ExposedRpcMethods.All.GetValueOrDefault(f.Rpc)));
        Assert.Equal(
            schemaNames.Except(NotExposedRpcMethods.All).Order(StringComparer.Ordinal),
            ExposedRpcMethods.All.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(schemaNames.Order(StringComparer.Ordinal), RpcMap.Methods.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("enableDebug", "isDebug", "isDebug")]
    [InlineData("registerDeepLinkListener", "subscribeForDeepLink", "registerDeeplinkListener")]
    [InlineData("unregisterDeepLinkListener", "unsubscribeForDeepLink", null)]
    public void WireAliasesMatchSchema(string name, string android, string? ios)
    {
        Assert.Equal(android, RpcMap.ForPlatform(name, "android")?.WireName);
        Assert.Equal(ios, RpcMap.ForPlatform(name, "ios")?.WireName);
    }

    [Theory]
    [InlineData("same", "same", Sdk)]
    [InlineData("same", null, Android)]
    [InlineData(null, "same", Ios)]
    public void Method_GetsFacadeInClassMatchingItsPlatforms(string? androidWire, string? iosWire, string file)
    {
        var files = Generate(RpcCodegenHarness.NewMethod(
            "setWidgetChannel",
            Params("""{"channel":{"type":"string"}}""", """["channel"]"""),
            androidWire: androidWire,
            iosWire: iosWire));

        Assert.Contains(
            """
                public Task SetWidgetChannel(string channel, CancellationToken cancellationToken = default)
                {
                    ArgumentNullException.ThrowIfNull(channel);
                    return _bridge.InvokeAsync("setWidgetChannel", RpcJson.Object(("channel", channel)), cancellationToken);
                }
            """.ReplaceLineEndings(),
            files[file]);
        foreach (var other in FacadeFiles.Where(f => f != file))
            Assert.DoesNotContain("SetWidgetChannel(", files[other]);
    }

    [Theory]
    [InlineData("""{"type":"string"}""", true, true)]
    [InlineData("""{"type":"array","items":{"type":"string"}}""", true, true)]
    [InlineData("""{"type":"object"}""", true, true)]
    [InlineData("""{"type":"object","additionalProperties":{"type":"string"}}""", true, true)]
    [InlineData("""{"oneOf":[{"type":"integer"},{"type":"string"}]}""", true, true)]
    [InlineData("""{"type":"boolean"}""", true, false)]
    [InlineData("""{"type":"integer"}""", true, false)]
    [InlineData("""{"type":"number"}""", true, false)]
    [InlineData("""{"type":["string","null"]}""", true, false)]
    [InlineData("""{"type":["integer","null"]}""", true, false)]
    [InlineData("""{"type":"string"}""", false, false)]
    [InlineData("""{"type":"array","items":{"type":"string"}}""", false, false)]
    [InlineData("""{"type":"boolean","default":true}""", false, false)]
    public void NullGuard_OnlyForRequiredNonNullableReferenceParameters(string schema, bool required, bool guarded)
    {
        var files = Generate(RpcCodegenHarness.NewMethod(
            "setWidgetValue",
            Params($$"""{"value":{{schema}}}""", required ? """["value"]""" : "[]")));

        Assert.Equal(guarded, files[Sdk].Contains("ArgumentNullException.ThrowIfNull(value);", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("handlePushNotification", "pushPayload", true)]
    [InlineData("setSharingFilterForPartners", "partners", true)]
    [InlineData("setDeepLinkTimeout", "timeout", false)]
    [InlineData("stop", "shouldStop", false)]
    [InlineData("setHost", "hostPrefixName", false)]
    [InlineData("logAdRevenue", "additionalParameters", false)]
    public void NullGuard_OverriddenParameters_FollowTheOverrideFlag(string rpc, string param, bool guarded)
    {
        using var h = new RpcCodegenHarness();
        var output = h.Run(Count);
        var content = FacadeFiles.Select(f => output[f]).Single(c => c.Contains($"InvokeAsync(\"{rpc}\"", StringComparison.Ordinal));
        var method = MethodBody(content, rpc);

        Assert.Contains($" {param}", method);
        Assert.Equal(guarded, method.Contains($"ThrowIfNull({param});", StringComparison.Ordinal));
    }

    [Fact]
    public void NullGuard_MultipleGuards_AreOneStatementPerLineInParameterOrder()
    {
        var files = Generate(RpcCodegenHarness.NewMethod(
            "setWidgetPair",
            Params(
                """{"count":{"type":"integer"},"first":{"type":"string"},"second":{"type":"array","items":{"type":"string"}},"note":{"type":"string"}}""",
                """["count","first","second"]""")));

        Assert.Contains(
            """
                public Task SetWidgetPair(int count, string first, IEnumerable<string> second, string? note = null, CancellationToken cancellationToken = default)
                {
                    ArgumentNullException.ThrowIfNull(first);
                    ArgumentNullException.ThrowIfNull(second);
                    return _bridge.InvokeAsync("setWidgetPair", RpcJson.Object(("count", count), ("first", first), ("second", second), ("note", note)), cancellationToken);
                }
            """.ReplaceLineEndings(),
            files[Sdk]);
        Assert.DoesNotContain("ThrowIfNull(count)", files[Sdk], StringComparison.Ordinal);
        Assert.DoesNotContain("ThrowIfNull(note)", files[Sdk], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"type":"date"}""")]
    [InlineData("""{"type":"array","items":{"type":"integer"}}""")]
    public void NullGuard_UnknownRequiredType_FailsAtCodegenInsteadOfGuessing(string schema)
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(WithParam(schema));

        Assert.Throws<InvalidOperationException>(() => h.Run());
    }

    [Theory]
    [InlineData("""{"type":"string"}""", "string value")]
    [InlineData("""{"type":"boolean"}""", "bool value")]
    [InlineData("""{"type":"integer"}""", "int value")]
    [InlineData("""{"type":"number"}""", "double value")]
    [InlineData("""{"type":"array","items":{"type":"string"}}""", "IEnumerable<string> value")]
    [InlineData("""{"type":"object","additionalProperties":{"type":"string"}}""", "IReadOnlyDictionary<string, string> value")]
    [InlineData("""{"type":"object"}""", "IReadOnlyDictionary<string, object?> value")]
    [InlineData("""{"type":"object","additionalProperties":true}""", "IReadOnlyDictionary<string, object?> value")]
    [InlineData("""{"oneOf":[{"type":"integer"},{"type":"string"}]}""", "string value")]
    public void RequiredParameter_MapsPublicApiTypeToCSharpType(string schema, string declaration)
    {
        var files = Generate(RpcCodegenHarness.NewMethod(
            "setWidgetValue",
            Params($$"""{"value":{{schema}}}""", """["value"]""")));

        Assert.Contains(
            $"    public Task SetWidgetValue({declaration}, CancellationToken cancellationToken = default)",
            Lines(files[Sdk]));
    }

    [Fact]
    public void Parameters_RequiredFirstInSchemaOrderThenOptionalWithDefaults()
    {
        var files = Generate(RpcCodegenHarness.NewMethod(
            "setWidgetConfig",
            Params(
                """
                {"label":{"type":"string"},"displayName":{"type":["string","null"]},"autoRefresh":{"type":"boolean","default":true},
                 "refreshInterval":{"type":"integer"},"widgetId":{"type":"string"},"isSilent":{"type":"boolean","default":false},
                 "isMuted":{"type":"boolean"}}
                """,
                """["displayName","widgetId"]""")));

        var lines = Lines(files[Sdk]);
        Assert.Contains(
            "    public Task SetWidgetConfig(string? displayName, string widgetId, string? label = null, bool autoRefresh = true, int? refreshInterval = null, bool isSilent = false, bool? isMuted = null, CancellationToken cancellationToken = default)",
            lines);
        Assert.Contains(
            """        return _bridge.InvokeAsync("setWidgetConfig", RpcJson.Object(("displayName", displayName), ("widgetId", widgetId), ("label", label), ("autoRefresh", autoRefresh), ("refreshInterval", refreshInterval), ("isSilent", isSilent), ("isMuted", isMuted)), cancellationToken);""",
            lines);
    }

    [Theory]
    [InlineData("string", "async Task<string?>", """RpcBridge.ReadString(await _bridge.InvokeAsync("getWidgetState", cancellationToken: cancellationToken).ConfigureAwait(false))""")]
    [InlineData("boolean", "async Task<bool>", """RpcBridge.ReadBool(await _bridge.InvokeAsync("getWidgetState", cancellationToken: cancellationToken).ConfigureAwait(false))""")]
    [InlineData("null", "Task", """_bridge.InvokeAsync("getWidgetState", cancellationToken: cancellationToken)""")]
    public void Result_MapsToReturnTypeAndReader(string resultType, string returnType, string body)
    {
        var files = Generate(RpcCodegenHarness.NewMethod("getWidgetState", result: $$"""{"type":"{{resultType}}"}"""));

        var lines = Lines(files[Sdk]);
        Assert.Contains($"    public {returnType} GetWidgetState(CancellationToken cancellationToken = default)", lines);
        Assert.Contains($"        return {body};", lines);
    }

    [Fact]
    public void RpcMap_GetsEntryWithWireNamesAndMappings()
    {
        var files = Generate(
            RpcCodegenHarness.NewMethod(
                "setWidgetTheme",
                Params("""{"options":{"type":"object"},"theme":{"type":"string"}}""", """["options","theme"]"""),
                androidWire: "applyWidgetTheme",
                mappings: """
                {"android":{"/widgetId":{"from":"options","path":"/id"},
                            "/theme":{"from":"options","path":"/theme","transform":"androidWidgetTheme","valueMap":{"light":"LIGHT","dark":"DARK"}}},
                 "ios":{"/theme":{"from":"theme"}}}
                """),
            RpcCodegenHarness.NewMethod("getWidgetBadge", androidWire: null, iosWire: "widgetBadge"));

        var lines = Lines(files[Map]);
        Assert.Contains(
            """            ["setWidgetTheme"] = new MethodInfo(new PlatformRpc("applyWidgetTheme", new Dictionary<string, MappingSpec>(StringComparer.Ordinal) { ["/theme"] = new MappingSpec("options", Path: "/theme", Transform: "androidWidgetTheme", ValueMap: new Dictionary<string, string>(StringComparer.Ordinal) { ["dark"] = "DARK", ["light"] = "LIGHT" }), ["/widgetId"] = new MappingSpec("options", Path: "/id") }), new PlatformRpc("setWidgetTheme", new Dictionary<string, MappingSpec>(StringComparer.Ordinal) { ["/theme"] = new MappingSpec("theme") })),""",
            lines);
        Assert.Contains("""            ["getWidgetBadge"] = new MethodInfo(null, new PlatformRpc("widgetBadge", EmptyMaps)),""", lines);
    }

    [Fact]
    public void NewMethod_IsListedInExposedRpcMethodsWithItsFacade()
    {
        var files = Generate(
            RpcCodegenHarness.NewMethod("getWidgetCount", result: """{"type":"string"}"""),
            RpcCodegenHarness.NewMethod("setWidgetChannel", iosWire: null));

        var lines = Lines(files[Exposed]);
        Assert.Contains("""        ["getWidgetCount"] = "AppsFlyerSdk.GetWidgetCount",""", lines);
        Assert.Contains("""        ["setWidgetChannel"] = "AndroidApi.SetWidgetChannel",""", lines);
    }

    [Fact]
    public void NewMethodListedInNotExposed_GetsRpcMapEntryOnly()
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(RpcCodegenHarness.NewMethod("setWidgetDebugHooks"));
        h.NotExposed.Add("setWidgetDebugHooks");

        var files = h.Run();

        Assert.Contains("""            ["setWidgetDebugHooks"] = new MethodInfo(new PlatformRpc("setWidgetDebugHooks", EmptyMaps), new PlatformRpc("setWidgetDebugHooks", EmptyMaps)),""", Lines(files[Map]));
        Assert.DoesNotContain("setWidgetDebugHooks", files[Exposed]);
        foreach (var file in FacadeFiles)
            Assert.DoesNotContain("SetWidgetDebugHooks(", files[file]);
    }

    [Fact]
    public void AllFiles_CarrySchemaVersionHeader()
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(RpcCodegenHarness.NewMethod("getWidgetCount", result: """{"type":"string"}"""));
        var original = (string)h.Schema["schemaVersion"]!;

        AssertHeader(h.Run(), original);

        h.Schema["schemaVersion"] = "9.9.9-widgets";
        var files = h.Run();

        AssertHeader(files, "9.9.9-widgets");
        Assert.All(files.Values, content => Assert.DoesNotContain($"// schemaVersion {original}", content));
    }

    [Theory]
    [InlineData(true, "Expected 84 methods, got 85")]
    [InlineData(false, "Expected 84 methods, got 83")]
    public void CountGuard_AddedOrRemovedMethod_ThrowsBeforeWritingAnything(bool add, string expected)
    {
        using var h = new RpcCodegenHarness();
        if (add)
            h.Methods.Add(RpcCodegenHarness.NewMethod(NewName));
        else
            h.RemoveMethod("setCurrencyCode");

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run(Count));

        Assert.Contains(expected, ex.Message);
        Assert.Empty(Directory.GetFiles(h.GeneratedDir));
    }

    [Theory]
    [InlineData("""{"type":"array","items":{"type":"integer"}}""", "unsupported publicApi type 'array'")]
    [InlineData("""{"type":"array","items":{"type":"object"}}""", "unsupported publicApi type 'array'")]
    [InlineData("""{"type":"null"}""", "unsupported publicApi type 'null'")]
    [InlineData("""{"type":"date"}""", "unsupported publicApi type 'date'")]
    [InlineData("""{"type":"array"}""", "missing 'items'")]
    [InlineData("""{"type":["string","integer"]}""", "unsupported union type")]
    [InlineData("""{"oneOf":[{"type":"integer"},{"type":"boolean"}]}""", "unsupported oneOf")]
    public void UnsupportedParameterType_ThrowsNamingTheParam(string paramSchema, string expected)
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(WithParam(paramSchema));

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"{NewName}: param 'windowDays': {expected}", ex.Message);
    }

    [Fact]
    public void FacadeFailure_LeavesPreviouslyGeneratedFilesUntouched()
    {
        using var h = new RpcCodegenHarness();
        var before = h.Run();
        h.Methods.Add(WithParam("""{"type":"date"}"""));

        Assert.Throws<InvalidOperationException>(() => h.Run());

        var after = Directory.GetFiles(h.GeneratedDir)
            .ToDictionary(f => Path.GetFileName(f), File.ReadAllText, StringComparer.Ordinal);
        Assert.Equal(before, after);
    }

    [Theory]
    [InlineData("integer")]
    [InlineData("number")]
    [InlineData("object")]
    [InlineData("array")]
    public void UnsupportedResultType_ThrowsNamingTheMethod(string type)
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(RpcCodegenHarness.NewMethod(NewName, result: $$"""{"type":"{{type}}"}"""));

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"{NewName}: unsupported publicApi result '{type}'", ex.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SchemaVersionMissingOrNull_ThrowsNamingTheKey(bool presentButNull)
    {
        using var h = new RpcCodegenHarness();
        if (presentButNull)
            h.Schema["schemaVersion"] = null;
        else
            h.Schema.Remove("schemaVersion");

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains("schema: missing 'schemaVersion'", ex.Message);
    }

    [Theory]
    [InlineData("publicApi")]
    [InlineData("rpc")]
    public void MethodMissingRequiredProperty_ThrowsNamingMethodAndKey(string property)
    {
        using var h = new RpcCodegenHarness();
        h.Method("setCurrencyCode").Remove(property);

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"setCurrencyCode: missing '{property}'", ex.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MethodNameMissingOrNull_ThrowsNamingTheIndex(bool presentButNull)
    {
        using var h = new RpcCodegenHarness();
        var method = h.Method("setCurrencyCode");
        var index = h.Methods.IndexOf(method);
        if (presentButNull)
            method["name"] = null;
        else
            method.Remove("name");

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"methods[{index}]: missing 'name'", ex.Message);
    }

    [Fact]
    public void DuplicateMethodName_Throws()
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(RpcCodegenHarness.NewMethod(NewName));
        h.Methods.Add(RpcCodegenHarness.NewMethod(NewName));

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"{NewName}: duplicate method name in schema", ex.Message);
    }

    [Fact]
    public void MethodWithNoPlatform_Throws()
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(RpcCodegenHarness.NewMethod(NewName, androidWire: null, iosWire: null));

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"{NewName}: rpc has neither an android nor an ios method", ex.Message);
    }

    [Fact]
    public void InvalidJson_ThrowsJsonException()
    {
        using var h = new RpcCodegenHarness();
        Assert.ThrowsAny<JsonException>(() => h.RunRaw("""{"schemaVersion":"1.0.0","methods":["""));
    }

    [Fact]
    public void SchemaFileMissing_ThrowsFileNotFound()
    {
        using var h = new RpcCodegenHarness();
        Assert.Throws<FileNotFoundException>(() => h.RunRaw(schemaJson: null));
    }

    [Theory]
    [InlineData(null, "rpc.ios: missing 'method'")]
    [InlineData("", "rpc.ios: 'method' must be a non-empty string")]
    public void PlatformObjectWithNullOrEmptyMethod_Throws(string? iosWire, string expected)
    {
        using var h = new RpcCodegenHarness();
        var method = RpcCodegenHarness.NewMethod(NewName);
        method["rpc"]!["ios"]!["method"] = iosWire;
        h.Methods.Add(method);

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"{NewName}: {expected}", ex.Message);
    }

    [Theory]
    [InlineData("""{"/windowUnit":{"path":"/unit"}}""", "mappings.android['/windowUnit']: missing 'from'")]
    [InlineData("""{"/windowDays":{"from":"windowDay"}}""", "mappings.android['/windowDays']: 'from' names 'windowDay', which is not a publicApi parameter")]
    public void MalformedMapping_ThrowsNamingMethodAndEntry(string androidMappings, string expected)
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(WithMappings($$$"""{"android":{{{androidMappings}}},"ios":{}}"""));

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"{NewName}: {expected}", ex.Message);
    }

    [Fact]
    public void MappingForPlatformWithNullRpc_Throws()
    {
        using var h = new RpcCodegenHarness();
        var method = WithMappings("""{"android":{},"ios":{"/windowDays":{"from":"windowDays"}}}""");
        method["rpc"]!["ios"] = null;
        h.Methods.Add(method);

        var ex = Assert.Throws<InvalidOperationException>(() => h.Run());

        Assert.Contains($"{NewName}: mappings.ios['/windowDays']: mapping for a platform whose rpc.ios is null", ex.Message);
    }

    [Fact]
    public void ValidMappingWithAllFields_IsAccepted()
    {
        using var h = new RpcCodegenHarness();
        h.Methods.Add(WithMappings(
            """{"android":{"/windowUnit":{"from":"unit","path":"/unit","transform":"androidUnit","valueMap":{"days":"DAYS"}}},"ios":null}"""));

        var line = h.Run()[Map].Split('\n').Single(l => l.Contains($"[\"{NewName}\"]", StringComparison.Ordinal));

        Assert.Contains(
            """["/windowUnit"] = new MappingSpec("unit", Path: "/unit", Transform: "androidUnit", ValueMap: new Dictionary<string, string>(StringComparer.Ordinal) { ["days"] = "DAYS" })""",
            line);
    }

    private static JsonObject WithMappings(string mappings) =>
        RpcCodegenHarness.NewMethod(
            NewName,
            publicParameters: """{"type":"object","properties":{"windowDays":{"type":"integer"},"unit":{"type":"string"}},"required":["windowDays"]}""",
            mappings: mappings);

    private static JsonObject WithParam(string paramSchema) =>
        RpcCodegenHarness.NewMethod(
            NewName,
            publicParameters: $$$"""{"type":"object","additionalProperties":false,"properties":{"windowDays":{{{paramSchema}}}},"required":["windowDays"]}""");

    private static IReadOnlyDictionary<string, string> Generate(params JsonObject[] methods)
    {
        using var h = new RpcCodegenHarness();
        foreach (var m in methods)
            h.Methods.Add(m);
        return h.Run();
    }

    private static string Params(string properties, string required) =>
        $$"""{"type":"object","properties":{{properties}},"required":{{required}}}""";

    // Text of the facade method that invokes the given rpc (from its signature line through the closing brace).
    private static string MethodBody(string content, string rpc)
    {
        var call = content.IndexOf($"InvokeAsync(\"{rpc}\"", StringComparison.Ordinal);
        Assert.True(call >= 0, $"{rpc} not found");
        var start = content.LastIndexOf("\n    p", call, StringComparison.Ordinal);
        var internalStart = content.LastIndexOf("\n    internal ", call, StringComparison.Ordinal);
        return content[Math.Max(start, internalStart)..call];
    }

    private static string[] Lines(string content) => content.Split(Environment.NewLine);

    private static void AssertHeader(IReadOnlyDictionary<string, string> files, string version)
    {
        Assert.Equal(GeneratedFiles, files.Keys.Order(StringComparer.Ordinal));
        Assert.All(files.Values, content => Assert.Equal($"// schemaVersion {version}", Lines(content)[1]));
    }

    private static void Reorder(RpcCodegenHarness h, Func<List<JsonNode?>, IEnumerable<JsonNode?>> order)
    {
        var reordered = order(h.Methods.Select(m => m?.DeepClone()).ToList()).ToList();
        h.Methods.Clear();
        foreach (var m in reordered)
            h.Methods.Add(m);
    }

    // Target is "Class.Method", the same shape as ExposedRpcMethods.All values.
    private static List<(string Target, string Signature, string Rpc)> Facades(IReadOnlyDictionary<string, string> output)
    {
        var facades = new List<(string Target, string Signature, string Rpc)>();
        foreach (var file in FacadeFiles)
        {
            string? signature = null;
            foreach (var line in output[file].Split('\n'))
            {
                if (Regex.IsMatch(line, "^    (?:public|internal) "))
                    signature = line.Trim();
                var call = Regex.Match(line, "InvokeAsync\\(\"([^\"]+)\"");
                if (call.Success)
                    facades.Add(($"{file[..file.IndexOf('.')]}.{Regex.Match(signature!, "(\\w+)\\(").Groups[1].Value}", signature!, call.Groups[1].Value));
            }
        }

        return facades;
    }
}

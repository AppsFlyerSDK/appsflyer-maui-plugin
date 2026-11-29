using System.Diagnostics;
using System.Text.Json;

// al: single-file codegen; split only if generators grow past ~400 LOC
namespace AppsFlyer.Maui.RpcCodegen;

internal static class Program
{
    internal const int ExpectedMethodCount = 84;

    public static void Main()
    {
        var repoRoot = FindRepoRoot();
        Run(repoRoot, Path.Combine(repoRoot, "schema", "appsflyer-plugins-rpc-schema.json"));
    }

    internal static void Run(
        string repoRoot,
        string schemaPath,
        int expectedMethodCount = ExpectedMethodCount,
        IReadOnlySet<string>? notExposed = null)
    {
        var mauiGenerated = Path.Combine(repoRoot, "src", "AppsFlyer.Maui", "Generated");

        Directory.CreateDirectory(mauiGenerated);

        using var doc = JsonDocument.Parse(File.ReadAllText(schemaPath));
        var root = doc.RootElement;
        var schemaVersion = RequiredString(root, "schemaVersion", "schema");
        var methods = ParseMethods(Required(root, "methods", "schema"));

        if (methods.Count != expectedMethodCount)
            throw new InvalidOperationException($"Expected {expectedMethodCount} methods, got {methods.Count}");

        var excluded = notExposed ?? NotExposedRpcMethods.All.ToHashSet(StringComparer.Ordinal);
        var generated = methods
            .Where(m => !HandExposed.ContainsKey(m.Name) && !excluded.Contains(m.Name))
            .ToList();

        // Generate everything before writing anything, so a failure never leaves Generated/ half-updated.
        var files = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["RpcMap.g.cs"] = GenerateRpcMap(methods, schemaVersion),
            ["ExposedRpcMethods.g.cs"] = GenerateExposedRpcMethods(
                schemaVersion,
                HandExposed.Concat(generated.Select(m => KeyValuePair.Create(m.Name, $"{FacadeClass(m)}.{CsName(m)}")))),
        };
        foreach (var className in new[] { "AppsFlyerSdk", "AndroidApi", "IosApi" })
            files[$"{className}.Rpc.g.cs"] = GenerateFacades(schemaVersion, className, generated.Where(m => FacadeClass(m) == className));

        foreach (var (file, content) in files)
        {
            var path = Path.Combine(mauiGenerated, file);
            var normalized = content.ReplaceLineEndings();
            if (!File.Exists(path) || File.ReadAllText(path) != normalized)
                File.WriteAllText(path, normalized);
        }

        Console.WriteLine($"RpcCodegen: wrote {methods.Count} methods (schema {schemaVersion}), {generated.Count} facades");
    }

    // Schema methods with a hand-written facade (custom models, lifecycle, listener wiring) → "Class.Method".
    // FacadeCoverageTests reflects on each target; rename here when the C# method is renamed.
    internal static readonly IReadOnlyDictionary<string, string> HandExposed = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["init"] = "AppsFlyerSdk.Init",
        ["generateInviteLink"] = "AppsFlyerSdk.GenerateInviteLink",
        ["setConsentData"] = "AppsFlyerSdk.SetConsentData",
        ["setDisableAdvertisingIdentifiers"] = "AppsFlyerSdk.SetDisableAdvertisingIdentifiers",
        ["updateServerUninstallToken"] = "AppsFlyerSdk.UpdateUninstallToken",
        ["validateAndLogInAppPurchase"] = "AppsFlyerSdk.ValidateAndLogInAppPurchase",
    };

    private static string FacadeClass(MethodModel m) => (m.Android, m.Ios) switch
    {
        (not null, not null) => "AppsFlyerSdk",
        (not null, null) => "AndroidApi",
        (null, not null) => "IosApi",
        _ => throw new UnreachableException($"{m.Name}: ParseMethods rejects methods with no platform"),
    };

    private static string CsName(MethodModel m) =>
        NameOverrides.GetValueOrDefault(m.Name) ?? char.ToUpperInvariant(m.Name[0]) + m.Name[1..];

    // Pre-codegen public signatures the schema would shape differently; kept source-compatible.
    private static readonly Dictionary<string, string> NameOverrides = new()
    {
        ["enableDebug"] = "SetDebug",
    };

    // Declaration plus whether the parameter is a required, non-nullable reference type (gets ThrowIfNull).
    private static readonly Dictionary<string, ParamDecl> ParamOverrides = new()
    {
        ["handlePushNotification.pushPayload"] = new("IReadOnlyDictionary<string, JsonElement> pushPayload", RequiresNullGuard: true),
        ["logAdRevenue.additionalParameters"] = new("IReadOnlyDictionary<string, string>? additionalParameters = null"),
        ["performDeepLinking.shouldTriggerSession"] = new("bool? shouldTriggerSession = null"),
        ["sendPushNotificationData.additionalParameters"] = new("IReadOnlyDictionary<string, string>? additionalParameters = null"),
        ["sendPushNotificationData.isRetargeting"] = new("bool? isRetargeting = null"),
        ["setDeepLinkTimeout.timeout"] = new("long timeout"),
        ["setHost.hostPrefixName"] = new("string? hostPrefixName = null"),
        ["setSharingFilterForPartners.partners"] = new("IEnumerable<string> partners", RequiresNullGuard: true),
        ["stop.shouldStop"] = new("bool shouldStop = true"),
    };

    // Called by UseAppsFlyer / Init, not by app code. FacadeCoverageTests asserts visibility from this set.
    internal static readonly HashSet<string> InternalFacades =
    [
        "collectDataFromLauncherActivity",
        "continueUserActivity",
        "handleLaunchOptions",
        "handleOpenUrl",
        "setPluginInfo",
    ];

    private static string GenerateFacades(string schemaVersion, string className, IEnumerable<MethodModel> methods) => $$"""
        // <auto-generated />
        // schemaVersion {{schemaVersion}}
        #nullable enable
        using System.Text.Json;
        using AppsFlyer.Maui.Internal;

        namespace AppsFlyer.Maui;

        public sealed partial class {{className}}
        {
        {{string.Join("\n\n", methods.Select(Facade))}}
        }

        """;

    private static string Facade(MethodModel m)
    {
        var parameters = PublicParameters(m);
        var args = parameters.Count == 0
            ? "cancellationToken: cancellationToken"
            : $"RpcJson.Object({string.Join(", ", parameters.Select(p => $"({Lit(p.Name)}, {p.Name})"))}), cancellationToken";
        var call = $"_bridge.InvokeAsync({Lit(m.Name)}, {args})";
        var resultSchema = Required(m.PublicApi, "result", $"{m.Name}: publicApi");
        var (returnType, body) = JsonType(resultSchema, $"{m.Name}: result").Type switch
        {
            "string" => ("async Task<string?>", $"RpcBridge.ReadString(await {call}.ConfigureAwait(false))"),
            "boolean" => ("async Task<bool>", $"RpcBridge.ReadBool(await {call}.ConfigureAwait(false))"),
            "null" => ("Task", call),
            var other => throw new InvalidOperationException($"{m.Name}: unsupported publicApi result '{other}'"),
        };
        var visibility = InternalFacades.Contains(m.Name) ? "internal" : "public";
        var declarations = parameters
            .Select(p => p.Declaration)
            .Append("CancellationToken cancellationToken = default");
        // Guards come from ParamDecl.RequiresNullGuard, set where the type is decided; never parsed back from the declaration.
        var guards = string.Concat(parameters
            .Where(p => p.RequiresNullGuard)
            .Select(p => $"ArgumentNullException.ThrowIfNull({p.Name});\n        "));

        return $$"""
                {{visibility}} {{returnType}} {{CsName(m)}}({{string.Join(", ", declarations)}})
                {
                    {{guards}}return {{body}};
                }
            """;
    }

    private static List<ParamModel> PublicParameters(MethodModel m)
    {
        var required = m.PublicApi.GetProperty("parameters").TryGetProperty("required", out var req)
            ? req.EnumerateArray().Select(r => r.GetString()).ToHashSet()
            : [];
        // C# needs optional parameters last; OrderBy is stable, so schema order holds otherwise.
        return PublicProperties(m.PublicApi, m.Name)
            .Select(p =>
            {
                var decl = ParamOverrides.GetValueOrDefault($"{m.Name}.{p.Name}")
                    ?? Declare(p.Name, p.Value, required.Contains(p.Name), $"{m.Name}: param '{p.Name}'");
                return new ParamModel(p.Name, decl.Declaration, decl.RequiresNullGuard);
            })
            .OrderBy(p => p.Declaration.Contains(" = ", StringComparison.Ordinal)).ToList();
    }

    private static IEnumerable<JsonProperty> PublicProperties(JsonElement publicApi, string name) =>
        Required(publicApi, "parameters", $"{name}: publicApi").TryGetProperty("properties", out var props)
            ? props.EnumerateObject()
            : [];

    private static ParamDecl Declare(string name, JsonElement schema, bool required, string where)
    {
        var (jsonType, nullable) = JsonType(schema, where);
        var (type, isValueType) = jsonType switch
        {
            "string" => ("string", false),
            "boolean" => ("bool", true),
            "integer" => ("int", true),
            "number" => ("double", true),
            "array" when JsonType(Required(schema, "items", where), $"{where} items").Type == "string" => ("IEnumerable<string>", false),
            "object" => (IsStringMap(schema) ? "IReadOnlyDictionary<string, string>" : "IReadOnlyDictionary<string, object?>", false),
            _ => throw new InvalidOperationException($"{where}: unsupported publicApi type '{jsonType}'"),
        };

        if (required)
            return new($"{type}{(nullable ? "?" : "")} {name}", RequiresNullGuard: !nullable && !isValueType);
        if (jsonType == "boolean" && schema.TryGetProperty("default", out var d))
            return new($"bool {name} = {(d.GetBoolean() ? "true" : "false")}");

        return new($"{type}? {name} = null");
    }

    private static bool IsStringMap(JsonElement schema) =>
        schema.TryGetProperty("additionalProperties", out var ap)
        && ap.ValueKind == JsonValueKind.Object
        && ap.TryGetProperty("type", out var t)
        && t.ValueKind == JsonValueKind.String
        && t.GetString() == "string";

    private static (string Type, bool Nullable) JsonType(JsonElement schema, string where)
    {
        // fbLoginId: integer | numeric string — the string form carries both.
        if (schema.TryGetProperty("oneOf", out var oneOf))
        {
            return oneOf.EnumerateArray().Any(o => JsonType(o, where).Type == "string")
                ? ("string", false)
                : throw new InvalidOperationException($"{where}: unsupported oneOf: {schema}");
        }

        var type = Required(schema, "type", where);
        if (type.ValueKind == JsonValueKind.String)
            return (type.GetString()!, false);

        var all = type.EnumerateArray().Select(t => t.GetString()!).ToList();
        var nonNull = all.Where(t => t != "null").ToList();
        return nonNull.Count == 1
            ? (nonNull[0], all.Contains("null"))
            : throw new InvalidOperationException($"{where}: unsupported union type: {type}");
    }

    private static JsonElement Required(JsonElement el, string key, string where) =>
        el.ValueKind == JsonValueKind.Object && el.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null
            ? v
            : throw new InvalidOperationException($"{where}: missing '{key}'");

    private static string RequiredString(JsonElement el, string key, string where) =>
        Required(el, key, where) is { ValueKind: JsonValueKind.String } v && v.GetString() is { Length: > 0 } s
            ? s
            : throw new InvalidOperationException($"{where}: '{key}' must be a non-empty string");

    private static string GenerateExposedRpcMethods(string schemaVersion, IEnumerable<KeyValuePair<string, string>> exposed) => $$"""
        // <auto-generated />
        // schemaVersion {{schemaVersion}}
        #nullable enable
        using System.Collections.Generic;

        namespace AppsFlyer.Maui.Generated;

        /// <summary>Schema method → C# facade ("Class.Method", hand or generated). Coverage = Exposed ∪ NotExposed.</summary>
        internal static class ExposedRpcMethods
        {
            public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>(StringComparer.Ordinal)
            {
        {{string.Join("\n", exposed.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"        [{Lit(kv.Key)}] = {Lit(kv.Value)},"))}}
            };
        }

        """;

    internal static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AppsFlyer.Maui.sln")))
                return dir.FullName;
        }

        throw new InvalidOperationException("Could not locate repo root (AppsFlyer.Maui.sln).");
    }

    private static List<MethodModel> ParseMethods(JsonElement methodsEl)
    {
        var list = new List<MethodModel>();
        var index = 0;
        foreach (var m in methodsEl.EnumerateArray())
        {
            var name = RequiredString(m, "name", $"methods[{index++}]");
            var rpc = Required(m, "rpc", name);
            var publicApi = Required(m, "publicApi", name);
            var android = ParsePlatform(rpc, "android", name);
            var ios = ParsePlatform(rpc, "ios", name);
            if (android is null && ios is null)
                throw new InvalidOperationException($"{name}: rpc has neither an android nor an ios method");

            var publicParams = PublicProperties(publicApi, name).Select(p => p.Name).ToHashSet(StringComparer.Ordinal);
            var androidMaps = ParseMappings(m, "android", name, android, publicParams);
            var iosMaps = ParseMappings(m, "ios", name, ios, publicParams);

            // al: skip callbackMappings/events — RpcBridge.HandleNativeEventJson owns native→public; nothing reads them at runtime
            list.Add(new MethodModel(name, android, ios, androidMaps, iosMaps, publicApi.Clone()));
        }

        var duplicate = list.GroupBy(x => x.Name, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null)
            throw new InvalidOperationException($"{duplicate.Key}: duplicate method name in schema");

        list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        return list;
    }

    // rpc.<platform>: null (or absent) is the schema's "unsupported" marker; anything else must name a wire method.
    private static string? ParsePlatform(JsonElement rpc, string platform, string name) =>
        !rpc.TryGetProperty(platform, out var plat) || plat.ValueKind == JsonValueKind.Null
            ? null
            : RequiredString(plat, "method", $"{name}: rpc.{platform}");

    private static IReadOnlyDictionary<string, MappingSpecModel> ParseMappings(
        JsonElement method,
        string platform,
        string name,
        string? rpc,
        IReadOnlySet<string> publicParams)
    {
        var result = new Dictionary<string, MappingSpecModel>(StringComparer.Ordinal);
        if (!method.TryGetProperty("mappings", out var mappings)
            || mappings.ValueKind == JsonValueKind.Null
            || !mappings.TryGetProperty(platform, out var plat)
            || plat.ValueKind == JsonValueKind.Null)
        {
            return result;
        }

        foreach (var prop in plat.EnumerateObject())
        {
            var entry = $"{name}: mappings.{platform}['{prop.Name}']";
            if (rpc is null)
                throw new InvalidOperationException($"{entry}: mapping for a platform whose rpc.{platform} is null");

            var from = RequiredString(prop.Value, "from", entry);
            if (!publicParams.Contains(from))
                throw new InvalidOperationException($"{entry}: 'from' names '{from}', which is not a publicApi parameter");

            var valueMap = prop.Value.TryGetProperty("valueMap", out var vm) && vm.EnumerateObject().Any()
                ? vm.EnumerateObject().ToDictionary(v => v.Name, v => v.Value.GetString()!, StringComparer.Ordinal)
                : null;
            result[prop.Name] = new MappingSpecModel(from, OptionalString(prop.Value, "path"), OptionalString(prop.Value, "transform"), valueMap);
        }

        return result;
    }

    private static string? OptionalString(JsonElement el, string key) =>
        el.TryGetProperty(key, out var v) ? v.GetString() : null;

    private static string GenerateRpcMap(IReadOnlyList<MethodModel> methods, string schemaVersion) => $$"""
        // <auto-generated />
        // schemaVersion {{schemaVersion}}
        #nullable enable
        using System.Collections.Generic;

        namespace AppsFlyer.Maui.Generated;

        /// <summary>Schema-derived RPC wire map (public name → platform wire + transforms).</summary>
        internal static class RpcMap
        {
            private static readonly IReadOnlyDictionary<string, MappingSpec> EmptyMaps =
                new Dictionary<string, MappingSpec>();

            /// <summary>publicApi → wire mapping entry (js-core MappingSpec parity).</summary>
            internal sealed record MappingSpec(
                string From,
                string? Path = null,
                string? Transform = null,
                IReadOnlyDictionary<string, string>? ValueMap = null);

            internal sealed record PlatformRpc(
                string WireName,
                IReadOnlyDictionary<string, MappingSpec> Mappings);

            internal sealed record MethodInfo(
                PlatformRpc? Android,
                PlatformRpc? Ios);

            public static readonly IReadOnlyDictionary<string, MethodInfo> Methods =
                new Dictionary<string, MethodInfo>(StringComparer.Ordinal)
                {
        {{string.Join("\n", methods.Select(m => $"            [{Lit(m.Name)}] = new MethodInfo({Platform(m.Android, m.AndroidMappings)}, {Platform(m.Ios, m.IosMappings)}),"))}}
                };

            public static PlatformRpc? ForPlatform(string publicName, string platform) =>
                Methods.TryGetValue(publicName, out var info)
                    ? platform switch
                    {
                        "android" => info.Android,
                        "ios" => info.Ios,
                        _ => null,
                    }
                    : null;
        }

        """;

    private static string Platform(string? wireName, IReadOnlyDictionary<string, MappingSpecModel> maps)
    {
        if (wireName is null)
            return "null";

        // ApplyMappings only copies mapped keys — EmptyMaps (pass-through) is safe only
        // when there are no mappings at all. Identity roots still must be emitted so
        // unmapped publicApi params are not silently dropped.
        var mapsExpr = maps.Count == 0
            ? "EmptyMaps"
            : Dict("MappingSpec", maps, Spec);
        return $"new PlatformRpc({Lit(wireName)}, {mapsExpr})";
    }

    private static string Spec(MappingSpecModel spec) =>
        $"new MappingSpec({Lit(spec.From)}"
        + (spec.Path is null ? "" : $", Path: {Lit(spec.Path)}")
        + (spec.Transform is null ? "" : $", Transform: {Lit(spec.Transform)}")
        + (spec.ValueMap is null ? "" : $", ValueMap: {Dict("string", spec.ValueMap, Lit)}")
        + ")";

    private static string Dict<T>(string valueType, IReadOnlyDictionary<string, T> map, Func<T, string> value) =>
        $"new Dictionary<string, {valueType}>(StringComparer.Ordinal) {{ {string.Join(", ", map.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => $"[{Lit(kv.Key)}] = {value(kv.Value)}"))} }}";

    private static string Lit(string s) => $"\"{s.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"";

    private sealed record ParamDecl(string Declaration, bool RequiresNullGuard = false);

    private sealed record ParamModel(string Name, string Declaration, bool RequiresNullGuard);

    private sealed record MappingSpecModel(
        string From,
        string? Path,
        string? Transform,
        IReadOnlyDictionary<string, string>? ValueMap);

    private sealed record MethodModel(
        string Name,
        string? Android,
        string? Ios,
        IReadOnlyDictionary<string, MappingSpecModel> AndroidMappings,
        IReadOnlyDictionary<string, MappingSpecModel> IosMappings,
        JsonElement PublicApi);
}

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

// al: single-file codegen; split only if generators grow past ~400 LOC
namespace AppsFlyer.Maui.RpcCodegen;

internal static class Program
{
    private const int ExpectedMethodCount = 84;

    public static int Main(string[] args)
    {
        var repoRoot = FindRepoRoot();
        var schemaPath = args.Length > 0
            ? Path.GetFullPath(args[0])
            : Path.Combine(repoRoot, "schema", "appsflyer-plugins-rpc-schema.json");

        var mauiGenerated = Path.Combine(repoRoot, "src", "AppsFlyer.Maui", "Generated");

        Directory.CreateDirectory(mauiGenerated);

        if (!File.Exists(schemaPath))
            throw new FileNotFoundException($"Schema not found: {schemaPath}");

        using var doc = JsonDocument.Parse(File.ReadAllText(schemaPath));
        var root = doc.RootElement;
        var schemaVersion = root.GetProperty("schemaVersion").GetString()
            ?? throw new InvalidOperationException("schemaVersion missing");
        var methods = ParseMethods(root.GetProperty("methods"));

        SelfCheck(methods);

        var notExposed = ReadNotExposed(repoRoot);
        var generated = methods
            .Where(m => !HandExposed.Contains(m.Name) && !notExposed.Contains(m.Name))
            .ToList();

        File.WriteAllText(Path.Combine(mauiGenerated, "RpcMap.g.cs"), GenerateRpcMap(methods, schemaVersion));
        File.WriteAllText(
            Path.Combine(mauiGenerated, "AppsFlyerSdk.Rpc.g.cs"),
            GenerateFacades(schemaVersion, "AppsFlyerSdk", guard: null, generated.Where(m => m.Android is not null && m.Ios is not null)));
        File.WriteAllText(
            Path.Combine(mauiGenerated, "AndroidApi.Rpc.g.cs"),
            GenerateFacades(schemaVersion, "AndroidApi", "EnsureAndroid", generated.Where(m => m.Android is not null && m.Ios is null)));
        File.WriteAllText(
            Path.Combine(mauiGenerated, "IosApi.Rpc.g.cs"),
            GenerateFacades(schemaVersion, "IosApi", "EnsureIos", generated.Where(m => m.Android is null && m.Ios is not null)));
        File.WriteAllText(
            Path.Combine(mauiGenerated, "ExposedRpcMethods.g.cs"),
            GenerateExposedRpcMethods(schemaVersion, HandExposed.Concat(generated.Select(m => m.Name))));

        Console.WriteLine($"RpcCodegen: wrote {methods.Count} methods (schema {schemaVersion}), {generated.Count} facades");
        return 0;
    }

    // Schema methods with a hand-written facade (custom models, lifecycle, listener wiring).
    private static readonly HashSet<string> HandExposed =
    [
        "init",
        "setPluginInfo",
        "registerConversionListener",
        "registerDeepLinkListener",
        "registerSessionReadyListener",
        "generateInviteLink",
        "setConsentData",
        "setDisableAdvertisingIdentifiers",
        "updateServerUninstallToken",
        "validateAndLogInAppPurchase",
    ];

    // Pre-codegen public signatures the schema would shape differently; kept source-compatible.
    private static readonly Dictionary<string, string> NameOverrides = new()
    {
        ["enableDebug"] = "SetDebug",
    };

    private static readonly Dictionary<string, string> ParamOverrides = new()
    {
        ["handlePushNotification.pushPayload"] = "IReadOnlyDictionary<string, JsonElement> pushPayload",
        ["logAdRevenue.additionalParameters"] = "IReadOnlyDictionary<string, string>? additionalParameters = null",
        ["performDeepLinking.shouldTriggerSession"] = "bool? shouldTriggerSession = null",
        ["sendPushNotificationData.additionalParameters"] = "IReadOnlyDictionary<string, string>? additionalParameters = null",
        ["sendPushNotificationData.isRetargeting"] = "bool? isRetargeting = null",
        ["setDeepLinkTimeout.timeout"] = "long timeout",
        ["setHost.hostPrefixName"] = "string? hostPrefixName = null",
        ["setSharingFilterForPartners.partners"] = "IEnumerable<string> partners",
        ["stop.shouldStop"] = "bool shouldStop = true",
    };

    // Called by UseAppsFlyer lifecycle hooks, not by app code.
    private static readonly HashSet<string> InternalFacades =
    [
        "collectDataFromLauncherActivity",
        "continueUserActivity",
        "handleLaunchOptions",
        "handleOpenUrl",
    ];

    // NotExposedRpcMethods.cs stays the single source for intentional gaps (public list + coverage test).
    private static HashSet<string> ReadNotExposed(string repoRoot) =>
        Regex.Matches(
                File.ReadAllText(Path.Combine(repoRoot, "src", "AppsFlyer.Maui", "NotExposedRpcMethods.cs")),
                "\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

    private static string GenerateFacades(
        string schemaVersion,
        string className,
        string? guard,
        IEnumerable<MethodModel> methods)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine($"// schemaVersion {schemaVersion}");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System.Text.Json;");
        sb.AppendLine("using AppsFlyer.Maui.Internal;");
        sb.AppendLine();
        sb.AppendLine("namespace AppsFlyer.Maui;");
        sb.AppendLine();
        sb.AppendLine($"public sealed partial class {className}");
        sb.AppendLine("{");
        var first = true;
        foreach (var m in methods)
        {
            if (!first)
                sb.AppendLine();
            first = false;
            AppendFacade(sb, m, guard);
        }

        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void AppendFacade(StringBuilder sb, MethodModel m, string? guard)
    {
        var parameters = PublicParameters(m);
        var args = parameters.Count == 0
            ? "cancellationToken: cancellationToken"
            : $"new {{ {string.Join(", ", parameters.Select(p => p.Name))} }}, cancellationToken";
        var call = $"_bridge.InvokeAsync(\"{Esc(m.Name)}\", {args})";
        var resultSchema = m.PublicApi.GetProperty("result");
        var (returnType, body) = JsonType(resultSchema).Type switch
        {
            "string" => ("async Task<string?>", $"RpcBridge.ReadString(await {call}.ConfigureAwait(false))"),
            "boolean" => ("async Task<bool>", $"RpcBridge.ReadBool(await {call}.ConfigureAwait(false))"),
            "null" => ("Task", call),
            var other => throw new InvalidOperationException($"{m.Name}: unsupported publicApi result '{other}'"),
        };
        var visibility = InternalFacades.Contains(m.Name) ? "internal" : "public";
        var csName = NameOverrides.GetValueOrDefault(m.Name) ?? char.ToUpperInvariant(m.Name[0]) + m.Name[1..];
        var declarations = parameters
            .Select(p => p.Declaration)
            .Append("CancellationToken cancellationToken = default");

        sb.AppendLine($"    {visibility} {returnType} {csName}({string.Join(", ", declarations)})");
        sb.AppendLine("    {");
        if (guard is not null)
            sb.AppendLine($"        {guard}();");
        sb.AppendLine($"        return {body};");
        sb.AppendLine("    }");
    }

    private static List<(string Name, string Declaration)> PublicParameters(MethodModel m)
    {
        var parameters = m.PublicApi.GetProperty("parameters");
        if (!parameters.TryGetProperty("properties", out var props))
            return [];

        var required = parameters.TryGetProperty("required", out var req)
            ? req.EnumerateArray().Select(r => r.GetString()!).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

        var list = props.EnumerateObject()
            .Select(p => (
                p.Name,
                ParamOverrides.GetValueOrDefault($"{m.Name}.{p.Name}")
                    ?? Declare(p.Name, p.Value, required.Contains(p.Name))))
            .ToList();

        // C# needs optional parameters last; OrderBy is stable, so schema order holds otherwise.
        return [.. list.OrderBy(p => p.Item2.Contains(" = ", StringComparison.Ordinal))];
    }

    private static string Declare(string name, JsonElement schema, bool required)
    {
        var (jsonType, nullable) = JsonType(schema);
        var type = jsonType switch
        {
            "string" => "string",
            "boolean" => "bool",
            "integer" => "int",
            "number" => "double",
            "array" when JsonType(schema.GetProperty("items")).Type == "string" => "IEnumerable<string>",
            "object" => IsStringMap(schema) ? "IReadOnlyDictionary<string, string>" : "IReadOnlyDictionary<string, object?>",
            _ => throw new InvalidOperationException($"param '{name}': unsupported publicApi type '{jsonType}'"),
        };

        if (required)
            return $"{type}{(nullable ? "?" : "")} {name}";
        if (jsonType == "boolean" && schema.TryGetProperty("default", out var d))
            return $"bool {name} = {(d.GetBoolean() ? "true" : "false")}";
        return $"{type}? {name} = null";
    }

    private static bool IsStringMap(JsonElement schema) =>
        schema.TryGetProperty("additionalProperties", out var ap)
        && ap.ValueKind == JsonValueKind.Object
        && ap.TryGetProperty("type", out var t)
        && t.ValueKind == JsonValueKind.String
        && t.GetString() == "string";

    private static (string Type, bool Nullable) JsonType(JsonElement schema)
    {
        // fbLoginId: integer | numeric string — the string form carries both.
        if (schema.TryGetProperty("oneOf", out var oneOf))
        {
            return oneOf.EnumerateArray().Any(o => JsonType(o).Type == "string")
                ? ("string", false)
                : throw new InvalidOperationException($"unsupported oneOf: {schema}");
        }

        var type = schema.GetProperty("type");
        if (type.ValueKind == JsonValueKind.String)
            return (type.GetString()!, false);

        var all = type.EnumerateArray().Select(t => t.GetString()!).ToList();
        var nonNull = all.Where(t => t != "null").ToList();
        return nonNull.Count == 1
            ? (nonNull[0], all.Contains("null"))
            : throw new InvalidOperationException($"unsupported union type: {type}");
    }

    private static string GenerateExposedRpcMethods(string schemaVersion, IEnumerable<string> exposed)
    {
        var names = new SortedSet<string>(exposed, StringComparer.Ordinal);
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine($"// schemaVersion {schemaVersion}");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine();
        sb.AppendLine("namespace AppsFlyer.Maui.Generated;");
        sb.AppendLine();
        sb.AppendLine("/// <summary>Schema methods with a facade (hand or generated). Coverage = Exposed ∪ NotExposed.</summary>");
        sb.AppendLine("internal static class ExposedRpcMethods");
        sb.AppendLine("{");
        sb.AppendLine("    public static readonly HashSet<string> All = new(StringComparer.Ordinal)");
        sb.AppendLine("    {");
        foreach (var name in names)
        {
            sb.Append("        \"");
            sb.Append(Esc(name));
            sb.AppendLine("\",");
        }

        sb.AppendLine("    };");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string FindRepoRoot()
    {
        // al: walk parents from cwd / assembly; fine for local + MSBuild Exec
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AppsFlyer.Maui.sln"))
                && Directory.Exists(Path.Combine(dir.FullName, "schema")))
                return dir.FullName;
            dir = dir.Parent;
        }

        var fromAsm = new DirectoryInfo(AppContext.BaseDirectory);
        while (fromAsm is not null)
        {
            if (File.Exists(Path.Combine(fromAsm.FullName, "AppsFlyer.Maui.sln")))
                return fromAsm.FullName;
            fromAsm = fromAsm.Parent;
        }

        throw new InvalidOperationException("Could not locate repo root (AppsFlyer.Maui.sln).");
    }

    private static List<MethodModel> ParseMethods(JsonElement methodsEl)
    {
        var list = new List<MethodModel>();
        foreach (var m in methodsEl.EnumerateArray())
        {
            var name = m.GetProperty("name").GetString()
                ?? throw new InvalidOperationException("method missing name");
            var rpc = m.GetProperty("rpc");
            var android = ParsePlatform(rpc, "android");
            var ios = ParsePlatform(rpc, "ios");

            var mappings = m.TryGetProperty("mappings", out var maps) ? maps : default;
            var androidMaps = ParseMappings(mappings, "android");
            var iosMaps = ParseMappings(mappings, "ios");

            // al: skip callbackMappings/events — EventRouter owns native→public; nothing reads them at runtime
            list.Add(new MethodModel(name, android, ios, androidMaps, iosMaps, m.GetProperty("publicApi").Clone()));
        }

        list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
        return list;
    }

    private static PlatformModel? ParsePlatform(JsonElement rpc, string platform)
    {
        if (!rpc.TryGetProperty(platform, out var plat) || plat.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;

        // al: missing platform is usually rpc.ios/android = null; also treat absent/null method as unsupported
        if (!plat.TryGetProperty("method", out var methodEl) || methodEl.ValueKind != JsonValueKind.String)
            return null;

        var wire = methodEl.GetString();
        if (string.IsNullOrEmpty(wire))
            return null;

        // al: RequiredParams unread at runtime — SelfCheck pins wires/mappings only
        return new PlatformModel(wire);
    }

    private static IReadOnlyDictionary<string, MappingSpecModel> ParseMappings(JsonElement mappings, string platform)
    {
        var result = new Dictionary<string, MappingSpecModel>(StringComparer.Ordinal);
        if (mappings.ValueKind != JsonValueKind.Object)
            return result;
        if (!mappings.TryGetProperty(platform, out var plat) || plat.ValueKind != JsonValueKind.Object)
            return result;

        foreach (var prop in plat.EnumerateObject())
        {
            if (prop.Value.ValueKind != JsonValueKind.Object
                || !prop.Value.TryGetProperty("from", out var from)
                || from.ValueKind != JsonValueKind.String)
                continue;

            string? path = null;
            if (prop.Value.TryGetProperty("path", out var pathEl) && pathEl.ValueKind == JsonValueKind.String)
                path = pathEl.GetString();

            string? transform = null;
            if (prop.Value.TryGetProperty("transform", out var trEl) && trEl.ValueKind == JsonValueKind.String)
                transform = trEl.GetString();

            Dictionary<string, string>? valueMap = null;
            if (prop.Value.TryGetProperty("valueMap", out var vmEl) && vmEl.ValueKind == JsonValueKind.Object)
            {
                valueMap = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var vm in vmEl.EnumerateObject())
                {
                    if (vm.Value.ValueKind == JsonValueKind.String)
                        valueMap[vm.Name] = vm.Value.GetString()!;
                }

                if (valueMap.Count == 0)
                    valueMap = null;
            }

            result[prop.Name] = new MappingSpecModel(from.GetString()!, path, transform, valueMap);
        }

        return result;
    }

    private static void SelfCheck(IReadOnlyList<MethodModel> methods)
    {
        if (methods.Count != ExpectedMethodCount)
            throw new InvalidOperationException($"Expected {ExpectedMethodCount} methods, got {methods.Count}");

        AssertWire(methods, "init", "init", "initialize");
        AssertWire(methods, "enableDebug", "isDebug", "isDebug");
        AssertWire(methods, "registerDeepLinkListener", "subscribeForDeepLink", "registerDeeplinkListener");
        AssertWire(methods, "unregisterDeepLinkListener", "unsubscribeForDeepLink", null);
        AssertWire(methods, "updateServerUninstallToken", "updateServerUninstallToken", "registerUninstall");

        AssertMapping(methods, "enableDebug", android: true, "/isDebug", "enabled", path: null);
        AssertMapping(methods, "generateInviteLink", android: true, "/customerId", "parameters", path: "/referrerCustomerId");
        AssertMapping(methods, "generateInviteLink", android: false, "/referrerCustomerId", "parameters", path: "/referrerCustomerId");
        AssertMapping(methods, "setLogLevel", android: true, "/logLevel", "logLevel", path: null, transform: "androidLogLevel");
    }

    private static void AssertWire(
        IReadOnlyList<MethodModel> methods,
        string name,
        string? android,
        string? ios)
    {
        var m = methods.FirstOrDefault(x => x.Name == name)
            ?? throw new InvalidOperationException($"Missing method '{name}' in schema");
        var a = m.Android?.WireName;
        var i = m.Ios?.WireName;
        if (a != android || i != ios)
            throw new InvalidOperationException(
                $"Wire alias mismatch for '{name}': android={a ?? "null"} ios={i ?? "null"} (expected android={android ?? "null"} ios={ios ?? "null"})");
    }

    private static void AssertMapping(
        IReadOnlyList<MethodModel> methods,
        string name,
        bool android,
        string target,
        string from,
        string? path,
        string? transform = null)
    {
        var m = methods.FirstOrDefault(x => x.Name == name)
            ?? throw new InvalidOperationException($"Missing method '{name}'");
        var maps = android ? m.AndroidMappings : m.IosMappings;
        if (!maps.TryGetValue(target, out var spec)
            || spec.From != from
            || spec.Path != path
            || spec.Transform != transform)
        {
            throw new InvalidOperationException(
                $"Mapping mismatch {name} {(android ? "android" : "ios")} {target}: got from={spec?.From} path={spec?.Path} transform={spec?.Transform}");
        }
    }

    private static string GenerateRpcMap(IReadOnlyList<MethodModel> methods, string schemaVersion)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated />");
        sb.AppendLine($"// schemaVersion {schemaVersion}");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine();
        sb.AppendLine("namespace AppsFlyer.Maui.Generated;");
        sb.AppendLine();
        sb.AppendLine("/// <summary>Schema-derived RPC wire map (public name → platform wire + transforms).</summary>");
        sb.AppendLine("internal static class RpcMap");
        sb.AppendLine("{");
        sb.AppendLine("    private static readonly IReadOnlyDictionary<string, MappingSpec> EmptyMaps =");
        sb.AppendLine("        new Dictionary<string, MappingSpec>();");
        sb.AppendLine();
        sb.AppendLine("    /// <summary>publicApi → wire mapping entry (js-core MappingSpec parity).</summary>");
        sb.AppendLine("    internal sealed record MappingSpec(");
        sb.AppendLine("        string From,");
        sb.AppendLine("        string? Path = null,");
        sb.AppendLine("        string? Transform = null,");
        sb.AppendLine("        IReadOnlyDictionary<string, string>? ValueMap = null);");
        sb.AppendLine();
        sb.AppendLine("    internal sealed record PlatformRpc(");
        sb.AppendLine("        string WireName,");
        sb.AppendLine("        IReadOnlyDictionary<string, MappingSpec> Mappings);");
        sb.AppendLine();
        sb.AppendLine("    internal sealed record MethodInfo(");
        sb.AppendLine("        PlatformRpc? Android,");
        sb.AppendLine("        PlatformRpc? Ios);");
        sb.AppendLine();
        sb.AppendLine("    public static readonly IReadOnlyDictionary<string, MethodInfo> Methods =");
        sb.AppendLine("        new Dictionary<string, MethodInfo>(StringComparer.Ordinal)");
        sb.AppendLine("        {");

        foreach (var m in methods)
        {
            sb.Append("            [\"");
            sb.Append(Esc(m.Name));
            sb.Append("\"] = new MethodInfo(");
            AppendPlatform(sb, m.Android, m.AndroidMappings);
            sb.Append(", ");
            AppendPlatform(sb, m.Ios, m.IosMappings);
            sb.AppendLine("),");
        }

        sb.AppendLine("        };");
        sb.AppendLine();
        sb.AppendLine("    public static PlatformRpc? ForPlatform(string publicName, string platform) =>");
        sb.AppendLine("        Methods.TryGetValue(publicName, out var info)");
        sb.AppendLine("            ? platform switch");
        sb.AppendLine("            {");
        sb.AppendLine("                \"android\" => info.Android,");
        sb.AppendLine("                \"ios\" => info.Ios,");
        sb.AppendLine("                _ => null,");
        sb.AppendLine("            }");
        sb.AppendLine("            : null;");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void AppendPlatform(
        StringBuilder sb,
        PlatformModel? plat,
        IReadOnlyDictionary<string, MappingSpecModel> mappings)
    {
        if (plat is null)
        {
            sb.Append("null");
            return;
        }

        sb.Append("new PlatformRpc(\"");
        sb.Append(Esc(plat.WireName));
        sb.Append("\", ");
        AppendMappingDict(sb, mappings);
        sb.Append(')');
    }

    private static void AppendMappingDict(StringBuilder sb, IReadOnlyDictionary<string, MappingSpecModel> map)
    {
        if (map.Count == 0)
        {
            sb.Append("EmptyMaps");
            return;
        }

        sb.Append("new Dictionary<string, MappingSpec>(StringComparer.Ordinal) { ");
        var first = true;
        foreach (var kv in map.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (!first) sb.Append(", ");
            first = false;
            sb.Append("[\"");
            sb.Append(Esc(kv.Key));
            sb.Append("\"] = ");
            AppendMappingSpec(sb, kv.Value);
        }

        sb.Append(" }");
    }

    private static void AppendMappingSpec(StringBuilder sb, MappingSpecModel spec)
    {
        sb.Append("new MappingSpec(\"");
        sb.Append(Esc(spec.From));
        sb.Append('"');
        if (spec.Path is not null)
        {
            sb.Append(", Path: \"");
            sb.Append(Esc(spec.Path));
            sb.Append('"');
        }

        if (spec.Transform is not null)
        {
            sb.Append(", Transform: \"");
            sb.Append(Esc(spec.Transform));
            sb.Append('"');
        }

        if (spec.ValueMap is not null)
        {
            sb.Append(", ValueMap: ");
            AppendStringDict(sb, spec.ValueMap);
        }

        sb.Append(')');
    }

    private static void AppendStringDict(StringBuilder sb, IReadOnlyDictionary<string, string> map)
    {
        sb.Append("new Dictionary<string, string>(StringComparer.Ordinal) { ");
        var first = true;
        foreach (var kv in map.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (!first) sb.Append(", ");
            first = false;
            sb.Append("[\"");
            sb.Append(Esc(kv.Key));
            sb.Append("\"] = \"");
            sb.Append(Esc(kv.Value));
            sb.Append('"');
        }

        sb.Append(" }");
    }

    private static string Esc(string s) => s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    private sealed record PlatformModel(string WireName);

    private sealed record MappingSpecModel(
        string From,
        string? Path,
        string? Transform,
        IReadOnlyDictionary<string, string>? ValueMap);

    private sealed record MethodModel(
        string Name,
        PlatformModel? Android,
        PlatformModel? Ios,
        IReadOnlyDictionary<string, MappingSpecModel> AndroidMappings,
        IReadOnlyDictionary<string, MappingSpecModel> IosMappings,
        JsonElement PublicApi);
}

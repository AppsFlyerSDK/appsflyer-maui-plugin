using System.Text.Json.Nodes;
using AppsFlyer.Maui.RpcCodegen;

namespace AppsFlyer.Maui.Tests;

/// <summary>Runs RpcCodegen against a temp copy of the real schema so tests can mutate it safely.</summary>
internal sealed class RpcCodegenHarness : IDisposable
{
    public const int RealMethodCount = 84;

    public static readonly string RepoRoot = Program.FindRepoRoot();

    private readonly string _root = Path.Combine(Path.GetTempPath(), "rpccodegen-" + Guid.NewGuid().ToString("N"));

    public RpcCodegenHarness()
    {
        Schema = JsonNode.Parse(File.ReadAllText(Path.Combine(RepoRoot, "schema", "appsflyer-plugins-rpc-schema.json")))!.AsObject();
        Directory.CreateDirectory(Path.Combine(_root, "src", "AppsFlyer.Maui"));
        File.Copy(
            Path.Combine(RepoRoot, "src", "AppsFlyer.Maui", "NotExposedRpcMethods.cs"),
            NotExposedPath);
    }

    /// <summary>Mutable copy of the real schema; edit before calling <see cref="Run"/>.</summary>
    public JsonObject Schema { get; }

    public JsonArray Methods => Schema["methods"]!.AsArray();

    public string NotExposedPath => Path.Combine(_root, "src", "AppsFlyer.Maui", "NotExposedRpcMethods.cs");

    public string GeneratedDir => Path.Combine(_root, "src", "AppsFlyer.Maui", "Generated");

    public JsonObject Method(string name) =>
        Methods.Single(m => (string?)m!["name"] == name)!.AsObject();

    public void RemoveMethod(string name) => Methods.Remove(Method(name));

    /// <summary>Writes <see cref="Schema"/>, runs codegen, and returns generated file name → content.</summary>
    public IReadOnlyDictionary<string, string> Run(int? expectedMethodCount = null)
    {
        var schemaPath = Path.Combine(_root, "schema.json");
        File.WriteAllText(schemaPath, Schema.ToJsonString());
        Program.Run(_root, schemaPath, expectedMethodCount ?? Methods.Count);
        return Directory.GetFiles(GeneratedDir)
            .ToDictionary(f => Path.GetFileName(f), File.ReadAllText, StringComparer.Ordinal);
    }

    /// <summary>A method entry shaped like the real schema; pass null for a platform to omit it.</summary>
    public static JsonObject NewMethod(
        string name,
        string publicParameters = """{"type":"object","additionalProperties":false,"maxProperties":0}""",
        string result = """{"type":"null"}""",
        string? androidWire = "same",
        string? iosWire = "same",
        string mappings = """{"android":{},"ios":{}}""")
    {
        JsonNode? Platform(string? wire) => wire is null
            ? null
            : JsonNode.Parse($$"""{"method":"{{(wire == "same" ? name : wire)}}","parameters":{"type":"object"},"result":{{result}}}""");

        return new JsonObject
        {
            ["name"] = name,
            ["rpc"] = new JsonObject { ["android"] = Platform(androidWire), ["ios"] = Platform(iosWire) },
            ["publicApi"] = JsonNode.Parse($$"""{"delivery":"awaitable","parameters":{{publicParameters}},"result":{{result}}}"""),
            ["mappings"] = JsonNode.Parse(mappings),
        };
    }

    /// <summary>Runs codegen on raw schema text (null = no schema file) in a throwaway root.</summary>
    public static void RunEphemeral(string? schemaJson)
    {
        var root = Path.Combine(Path.GetTempPath(), "rpccodegen-" + Guid.NewGuid().ToString("N"));
        var schemaPath = Path.Combine(root, "schema.json");
        try
        {
            Directory.CreateDirectory(root);
            if (schemaJson is not null)
                File.WriteAllText(schemaPath, schemaJson);
            Program.Run(root, schemaPath, RealMethodCount);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, recursive: true);
    }
}

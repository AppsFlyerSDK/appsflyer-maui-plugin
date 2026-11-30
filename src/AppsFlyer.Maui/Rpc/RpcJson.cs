using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace AppsFlyer.Maui.Internal;

/// <summary>
/// Reflection-free facade params → <see cref="JsonNode"/> (trim/AOT safe).
/// Utf8JsonWriter writes numbers culture-invariant.
/// </summary>
internal static class RpcJson
{
    /// <summary>Top-level params object; null values are omitted.</summary>
    public static JsonObject Object(params (string Name, object? Value)[] properties)
    {
        var obj = new JsonObject();
        foreach (var (name, value) in properties)
        {
            if (value is not null)
                obj[name] = Node(value);
        }

        return obj;
    }

    public static JsonNode? Node(object? value) => value switch
    {
        null => null,
        JsonNode node => node.DeepClone(),
        JsonElement { ValueKind: JsonValueKind.Undefined } => null,
        JsonElement element => JsonNode.Parse(element.GetRawText()),
        string s => JsonValue.Create(s),
        bool b => JsonValue.Create(b),
        int i => JsonValue.Create(i),
        long l => JsonValue.Create(l),
        short s => JsonValue.Create(s),
        byte by => JsonValue.Create(by),
        sbyte sb => JsonValue.Create(sb),
        ushort us => JsonValue.Create(us),
        uint ui => JsonValue.Create(ui),
        ulong ul => JsonValue.Create(ul),
        // al: NaN/Infinity → 0 (Unity MiniJSON parity)
        double d => JsonValue.Create(double.IsFinite(d) ? d : 0d),
        float f => JsonValue.Create(float.IsFinite(f) ? f : 0f),
        decimal m => JsonValue.Create(m),
        DateTime dt => JsonValue.Create(dt.ToString("O", CultureInfo.InvariantCulture)),
        DateTimeOffset dto => JsonValue.Create(dto.ToString("O", CultureInfo.InvariantCulture)),
        IEnumerable<KeyValuePair<string, object?>> map => ToObject(map),
        IEnumerable<KeyValuePair<string, string>> map => ToObject(map),
        IEnumerable<KeyValuePair<string, JsonElement>> map => ToObject(map),
        IDictionary map => ToObject(map),
        IEnumerable items => ToArray(items),
        // al: enums, Guid, and custom types become their invariant string; no reflection walk of POCOs
        _ => JsonValue.Create(Convert.ToString(value, CultureInfo.InvariantCulture)),
    };

    /// <summary>String representation of a JSON value; null for null or undefined.</summary>
    public static string? AsString(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Null or JsonValueKind.Undefined => null,
        _ => value.ToString(),
    };

    /// <summary>Cloned properties of <paramref name="element"/>; empty when it isn't an object.</summary>
    public static Dictionary<string, JsonElement> ToDictionary(JsonElement element)
    {
        var map = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
                map[prop.Name] = prop.Value.Clone();
        }

        return map;
    }

    private static JsonObject ToObject<T>(IEnumerable<KeyValuePair<string, T>> map)
    {
        var obj = new JsonObject();
        foreach (var (key, value) in map)
            obj[key] = Node(value);
        return obj;
    }

    private static JsonObject ToObject(IDictionary map)
    {
        var obj = new JsonObject();
        foreach (DictionaryEntry entry in map)
            obj[Convert.ToString(entry.Key, CultureInfo.InvariantCulture)!] = Node(entry.Value);
        return obj;
    }

    private static JsonArray ToArray(IEnumerable items)
    {
        var array = new JsonArray();
        foreach (var item in items)
            array.Add(Node(item));
        return array;
    }
}

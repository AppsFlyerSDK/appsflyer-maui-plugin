using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AppsFlyer.Maui.Samples.Shared;

/// <summary>
/// Port of the Flutter example's <c>AfQaLogger</c>: every line is <c>[AF_QA][tag] message</c>, read by
/// <c>af-scenario-runner</c>. Android writes to logcat; iOS writes to stdout and appends to
/// <c>Documents/af_qa_logs.txt</c>, which the runner reads off the simulator.
/// Shared by the QA and Smoke apps; Android uses logcat only (no stdout/file copy) so marker counts in plans aren't doubled.
/// </summary>
internal static class AfQaLogger
{
#if IOS
    static readonly Lock FileLock = new();
    static string? _filePath;
#endif

    /// <summary>Raised on every line so the UI can mirror the log. Fires on the logging thread.</summary>
    public static event Action<string>? LineLogged;

    public static void Init()
    {
#if IOS
        if (_filePath is not null)
            return;
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "af_qa_logs.txt");
            File.AppendAllText(path, $"[AF_QA][LOGGER] init: {path}\n");
            _filePath = path;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[AF_QA][LOGGER] init failed: {ex.Message}");
        }
#endif
    }

    public static void Log(string tag, string message)
    {
        var line = $"[AF_QA][{tag}] {message}";
#if ANDROID
        // One sink only: the runner counts some markers, so a second copy via stdout would double them.
        Android.Util.Log.Info("AF_QA", line);
#else
        Console.WriteLine(line);
#endif
#if IOS
        if (_filePath is not null)
        {
            // Synchronous append per line: the runner kills the process without giving buffered writers a flush.
            lock (FileLock)
            {
                try
                {
                    File.AppendAllText(_filePath, line + "\n");
                }
                catch (IOException)
                {
                }
            }
        }
#endif
        LineLogged?.Invoke(line);
    }

    public static void Result(string method, object? value) => Log(method, $"result: {Format(value)}");

    public static void Error(string method, object error) => Log(method, $"error: {Format(error)}");

    public static void Callback(string name, object? payload) => Log($"CALLBACK][{name}", $"received: {Format(payload)}");

    public static void AutoApis(string message) => Log("AUTO_APIS", message);

    /// <summary>
    /// Dart <c>toString</c> shape (<c>{key: value, ...}</c>, lowercase bools, no quotes) so plan patterns
    /// written against Flutter logs, such as <c>is_deferred: false</c>, match here too.
    /// </summary>
    public static string Format(object? value) => value switch
    {
        null => "null",
        string s => s,
        bool b => b ? "true" : "false",
        JsonElement e => FormatJson(e),
        IEnumerable<KeyValuePair<string, JsonElement>> map => FormatMap(map.Select(kv => (kv.Key, (object?)kv.Value))),
        IEnumerable<KeyValuePair<string, object?>> map => FormatMap(map.Select(kv => (kv.Key, kv.Value))),
        IEnumerable<KeyValuePair<string, string>> map => FormatMap(map.Select(kv => (kv.Key, (object?)kv.Value))),
        IEnumerable items => "[" + string.Join(", ", items.Cast<object?>().Select(Format)) + "]",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "null",
    };

    static string FormatMap(IEnumerable<(string Key, object? Value)> entries)
    {
        var sb = new StringBuilder("{");
        foreach (var (key, value) in entries)
        {
            if (sb.Length > 1)
                sb.Append(", ");
            sb.Append(key).Append(": ").Append(Format(value));
        }

        return sb.Append('}').ToString();
    }

    static string FormatJson(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.Object => FormatMap(e.EnumerateObject().Select(p => (p.Name, (object?)p.Value))),
        JsonValueKind.Array => "[" + string.Join(", ", e.EnumerateArray().Select(FormatJson)) + "]",
        JsonValueKind.String => e.GetString() ?? "null",
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null or JsonValueKind.Undefined => "null",
        _ => e.GetRawText(),
    };
}

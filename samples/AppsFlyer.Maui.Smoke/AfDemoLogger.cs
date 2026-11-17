namespace AppsFlyer.Maui.Samples.Smoke;

/// <summary>
/// Writes the <c>[AF_QA]</c> log contract that <c>af-scenario-runner.sh</c> greps.
/// Sinks: stdout, Android logcat (tag AF_QA), and <c>af_qa_logs.txt</c> in the app data dir.
/// The file is append-only on purpose: the runner counts auto-run markers across process restarts.
/// </summary>
internal static class AfDemoLogger
{
    public const string Tag = "AF_QA";
    public const string LogFileName = "af_qa_logs.txt";

    static readonly object Gate = new();
    static readonly string LogPath = Path.Combine(FileSystem.AppDataDirectory, LogFileName);

    /// <summary>Raised on every line so the UI can mirror the log. Fires on the logging thread.</summary>
    public static event Action<string>? LineLogged;

    /// <summary>
    /// Logs <c>[AF_QA]{section} {message}</c>, e.g. <c>Log("[startSDK]", "result: SUCCESS")</c>.
    /// </summary>
    public static void Log(string section, string message) => Write($"[{Tag}]{section} {message}");

    public static void Auto(string message) => Write($"[{Tag}][AUTO_APIS] {message}");

    static void Write(string line)
    {
        Console.WriteLine(line);
#if ANDROID
        Android.Util.Log.Info(Tag, line);
#endif
        lock (Gate)
        {
            try
            {
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
            catch (IOException ex)
            {
                Console.WriteLine($"[{Tag}][logger] file write failed: {ex.Message}");
            }
        }

        LineLogged?.Invoke(line);
    }
}

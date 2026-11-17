namespace AppsFlyer.Maui.Samples.Shared;

/// <summary>
/// Phase + card status hub. Persists Pass/Fail in Preferences so iOS phase-2 relaunch keeps earlier results.
/// </summary>
internal static class E2eStatus
{
    const string PrefPrefix = "af_qa_e2e_";
    const string PrefPhase = PrefPrefix + "phase";
    const string PrefDone = PrefPrefix + "suite_done";

    static readonly object Gate = new();
    static readonly Dictionary<string, bool?> States = new();
    static string _phase = "Idle";

    public static event Action<string, bool?>? Changed;
    public static event Action<string>? PhaseChanged;

    public static void SetPhase(string phase)
    {
        lock (Gate)
            _phase = phase;
        Preferences.Default.Set(PrefPhase, phase);
        PhaseChanged?.Invoke(phase);
    }

    public static void Set(string id, bool? pass)
    {
        lock (Gate)
            States[id] = pass;

        if (pass is null)
            Preferences.Default.Remove(PrefPrefix + id);
        else
            Preferences.Default.Set(PrefPrefix + id, pass.Value);

        if (id == "E2E-006" && pass is not null)
            Preferences.Default.Set(PrefDone, true);

        Changed?.Invoke(id, pass);
    }

    public static bool? Get(string id)
    {
        lock (Gate)
        {
            if (States.TryGetValue(id, out var v))
                return v;
        }

        var key = PrefPrefix + id;
        if (!Preferences.Default.ContainsKey(key))
            return null;
        return Preferences.Default.Get(key, false);
    }

    /// <summary>Restore prefs into memory and notify UI. Call once on page appear.</summary>
    public static void Load()
    {
        var phase = Preferences.Default.Get(PrefPhase, "Idle");
        lock (Gate)
            _phase = phase;
        PhaseChanged?.Invoke(phase);

        foreach (var id in new[] { "E2E-001", "E2E-002", "E2E-003", "E2E-004", "E2E-005", "E2E-006" })
        {
            var key = PrefPrefix + id;
            if (!Preferences.Default.ContainsKey(key))
                continue;
            var pass = Preferences.Default.Get(key, false);
            lock (Gate)
                States[id] = pass;
            Changed?.Invoke(id, pass);
        }
    }

    /// <summary>Wipe persisted + in-memory status (new suite or post-suite cleanup).</summary>
    public static void Clear()
    {
        foreach (var id in new[] { "E2E-001", "E2E-002", "E2E-003", "E2E-004", "E2E-005", "E2E-006" })
            Preferences.Default.Remove(PrefPrefix + id);
        Preferences.Default.Remove(PrefPhase);
        Preferences.Default.Remove(PrefDone);
        lock (Gate)
        {
            States.Clear();
            _phase = "Idle";
        }

        PhaseChanged?.Invoke("Idle");
        foreach (var id in new[] { "E2E-001", "E2E-002", "E2E-003", "E2E-004", "E2E-005", "E2E-006" })
            Changed?.Invoke(id, null);
    }

    public static bool SuiteDone => Preferences.Default.Get(PrefDone, false);

    /// <summary>
    /// al: clear only when prior suite finished and this launch is not a deep-link relaunch.
    /// </summary>
    public static void BeginColdSuiteIfNeeded(bool launchedWithDeepLink)
    {
        if (launchedWithDeepLink)
            return;
        if (SuiteDone || Get("E2E-006") is not null)
            Clear();
    }
}

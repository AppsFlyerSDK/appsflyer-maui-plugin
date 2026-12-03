namespace AppsFlyer.Maui.Samples.Shared;

/// <summary>
/// Phase + card status hub. Persists Pass/Fail in Preferences so iOS phase-2 relaunch keeps earlier results.
/// </summary>
internal static class E2eStatus
{
    const string PrefPrefix = "af_qa_e2e_";
    const string PrefPhase = PrefPrefix + "phase";

    static readonly string[] Ids = ["E2E-001", "E2E-002", "E2E-003", "E2E-004", "E2E-005", "E2E-006"];

    public static event Action<string, bool?>? Changed;
    public static event Action<string>? PhaseChanged;

    public static bool SuiteDone => Get("E2E-006") is not null;

    public static void SetPhase(string phase)
    {
        Preferences.Default.Set(PrefPhase, phase);
        PhaseChanged?.Invoke(phase);
    }

    public static void Set(string id, bool pass)
    {
        Preferences.Default.Set(PrefPrefix + id, pass);
        Changed?.Invoke(id, pass);
    }

    public static bool? Get(string id)
    {
        var key = PrefPrefix + id;
        return Preferences.Default.ContainsKey(key) ? Preferences.Default.Get(key, false) : null;
    }

    /// <summary>Restore prefs and notify UI. Call once on page appear.</summary>
    public static void Load()
    {
        PhaseChanged?.Invoke(Preferences.Default.Get(PrefPhase, "Idle"));

        foreach (var id in Ids)
        {
            if (Get(id) is { } pass)
                Changed?.Invoke(id, pass);
        }
    }

    /// <summary>Wipe persisted status (new suite or post-suite cleanup).</summary>
    public static void Clear()
    {
        foreach (var id in Ids)
            Preferences.Default.Remove(PrefPrefix + id);
        Preferences.Default.Remove(PrefPhase);

        PhaseChanged?.Invoke("Idle");
        foreach (var id in Ids)
            Changed?.Invoke(id, null);
    }

    /// <summary>
    /// al: clear only when prior suite finished and this launch is not a deep-link relaunch.
    /// </summary>
    public static void BeginColdSuiteIfNeeded(bool launchedWithDeepLink)
    {
        if (!launchedWithDeepLink && SuiteDone)
            Clear();
    }
}

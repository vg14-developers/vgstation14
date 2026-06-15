using Robust.Shared.Configuration;

namespace Content.Shared._vg.Harness;

/// <summary>
/// CVars that arm the in-game test harness. All default to inert values so the
/// harness is completely dormant in normal play.
/// </summary>
[CVarDefs]
public sealed class HarnessCVars
{
    /// <summary>Absolute path to a scenario JSON file. Empty = harness disabled
    /// (server side).</summary>
    public static readonly CVarDef<string> Scenario =
        CVarDef.Create("vg.harness.scenario", string.Empty, CVar.SERVERONLY);

    /// <summary>Absolute directory the harness writes artifacts to
    /// (results, state dumps; screenshot paths are derived from it).</summary>
    public static readonly CVarDef<string> ArtifactsDir =
        CVarDef.Create("vg.harness.artifacts_dir", string.Empty, CVar.SERVERONLY);

    /// <summary>Set on the client process to enable harness-driven behaviour
    /// (obey frame/screenshot/quit events).</summary>
    public static readonly CVarDef<bool> Client =
        CVarDef.Create("vg.harness.client", false, CVar.CLIENTONLY);
}

using System.Collections.Generic;

namespace Content.Shared._vg.Harness;

/// <summary>
/// Declarative test scenario the in-game harness executes. Deserialized from the
/// JSON file referenced by the <c>vg.harness.scenario</c> CVar.
/// </summary>
public sealed class HarnessScenario
{
    /// <summary>Human-readable label used in log output and artifact paths; need not be unique.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Absolute directory for artifacts. If null, the harness uses the
    /// <c>vg.harness.artifacts_dir</c> CVar.</summary>
    public string? ArtifactsDir { get; set; }

    public HarnessEnvironment? Environment { get; set; }

    public List<HarnessStep> Steps { get; set; } = new();
}

public sealed class HarnessEnvironment
{
    /// <summary>Floor tile prototype id laid down across the test grid.</summary>
    public string Tiles { get; set; } = "FloorSteel";

    /// <summary>Side length (in tiles) of the square test floor.</summary>
    public int Size { get; set; } = 7;

    /// <summary>Whether to spawn an ambient light so screenshots are not black.</summary>
    public bool Light { get; set; } = true;
}

/// <summary>
/// One scenario step. <see cref="Op"/> selects the action; other fields are
/// interpreted per-op (see the harness executor). Entity references use names
/// assigned by an earlier step's <see cref="As"/>; the reserved name "player"
/// resolves to the harness user.
/// </summary>
public sealed class HarnessStep
{
    /// <summary>The action this step performs: <c>spawn</c>, <c>giveToPlayer</c>, <c>pickup</c>, <c>interact</c>, <c>drink</c>, <c>teleportPlayer</c>, <c>frameCamera</c>, <c>wait</c>, <c>screenshot</c>, or <c>dumpState</c>.</summary>
    public string Op { get; set; } = string.Empty;

    /// <summary>Prototype id to spawn (spawn op).</summary>
    public string? Proto { get; set; }

    /// <summary>Name to bind the spawned entity to, for later reference.</summary>
    public string? As { get; set; }

    /// <summary>The entity acted upon, dumped, or framed (resolved by name; <c>"player"</c> resolves to the harness user).</summary>
    public string? Target { get; set; }

    /// <summary>The held item used in the interaction (e.g. the tool for InteractUsing, the weapon for Attack).</summary>
    public string? Using { get; set; }

    /// <summary>Interaction verb: <c>InteractUsing</c>, <c>Activate</c>, or <c>Attack</c>.</summary>
    public string? Verb { get; set; }

    /// <summary>Number of server ticks to wait (wait op).</summary>
    public int? Ticks { get; set; }

    /// <summary>Artifact name for the screenshot or dumpState output file (distinct from the scenario's Name).</summary>
    public string? Name { get; set; }

    /// <summary>Optional component-name filter for dumpState.</summary>
    public string[]? Components { get; set; }
}

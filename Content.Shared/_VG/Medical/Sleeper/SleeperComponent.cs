using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._VG.Medical.Sleeper;

/// <summary>
/// A medical pod that accepts a single mob and lets staff inject pre-stocked
/// reagents directly into the occupant's bloodstream via a UI. Emagging removes
/// the per-reagent overdose cap and applies passive damage to the occupant.
/// vg13 parity reference: code/game/machinery/Sleeper.dm.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class SleeperComponent : Component
{
    /// <summary>
    /// Name of the container slot that holds the occupant.
    /// </summary>
    public const string BodyContainerName = "body";

    /// <summary>
    /// Reagents that any sleeper can inject. vg13 Tier-1 list: inaprovaline,
    /// bicaridine, kelotane, dexalin, plus chloral hydrate as the soporific
    /// stand-in.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<ProtoId<ReagentPrototype>> AvailableReagents = new()
    {
        "Inaprovaline",
        "Bicaridine",
        "Kelotane",
        "Dexalin",
        "ChloralHydrate",
    };

    /// <summary>
    /// Per-reagent category bucket used to group the drug list in the UI.
    /// Values are arbitrary locale keys (sleeper-category-*) — reagents without
    /// an entry fall into the "other" bucket so unknown additions still render.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Dictionary<ProtoId<ReagentPrototype>, string> ReagentCategories = new()
    {
        ["Inaprovaline"] = "stabilizer",
        ["Bicaridine"] = "brute",
        ["Kelotane"] = "burn",
        ["Dexalin"] = "oxygen",
        ["ChloralHydrate"] = "sedative",
    };

    /// <summary>
    /// Per-reagent bloodstream cap for non-emagged operation. Once the patient
    /// has this much of the selected reagent in their bloodstream the sleeper
    /// refuses to inject more, modelling the vg13 overdose lockout.
    /// </summary>
    [DataField]
    public FixedPoint2 OverdoseCap = 20;

    /// <summary>
    /// Delay applied when inserting a mob (seconds).
    /// </summary>
    [DataField]
    public float EntryDelay = 2f;

    /// <summary>
    /// How often the UI is updated while open.
    /// </summary>
    [DataField]
    public TimeSpan UiUpdateInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Wall-clock accumulator for the UI refresh tick. Server-only.
    /// </summary>
    [ViewVariables]
    public float UiUpdateAccumulator;

    /// <summary>
    /// Wall-clock accumulator for the emag damage tick. Server-only.
    /// </summary>
    [ViewVariables]
    public float EmagDamageAccumulator;

    /// <summary>
    /// Seconds between emag-driven damage ticks. Antagonist content.
    /// </summary>
    [DataField]
    public float EmagDamageInterval = 2f;

    /// <summary>
    /// Whether this sleeper has been emagged. Antagonist content — removes the
    /// overdose cap and starts ticking heat/toxin damage on the occupant.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Emagged;

    /// <summary>
    /// Length of the wake cycle in seconds. vg13 default is 6 s at the lowest
    /// parts tier; upgrades shorten it, but parts upgrading isn't ported yet.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float WakeCycleDuration = 6f;

    /// <summary>
    /// When the current wake cycle finishes, or null if no cycle is running.
    /// Server authoritative — the client uses this to render the progress bar.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan? WakeCycleEndsAt;

    /// <summary>
    /// Reagents removed from the bloodstream when a wake cycle completes —
    /// keeps the patient from immediately falling back asleep on chloral.
    /// </summary>
    [DataField]
    public List<ProtoId<ReagentPrototype>> WakeClearsReagents = new()
    {
        "ChloralHydrate",
    };

    /// <summary>
    /// Container ref. Populated in <see cref="SharedSleeperSystem"/> on init.
    /// </summary>
    [ViewVariables]
    public ContainerSlot BodyContainer = default!;
}

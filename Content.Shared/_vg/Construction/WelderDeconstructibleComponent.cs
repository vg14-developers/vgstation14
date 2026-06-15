using Content.Shared.DoAfter;
using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.Construction;

/// <summary>
/// Lets an entity be destructively deconstructed with one or more tools: a single
/// do-after destroys the entity and spawns a stack of salvage in its place. Each
/// <see cref="ToolDeconstructEntry"/> binds a tool quality to its own timing, fuel
/// cost, and salvage output, so a single entity can offer several deconstruct paths
/// (e.g. the vg13 wooden barrel: a crowbar yields wood, a welder yields metal).
///
/// Ports vg13's cauldron/barrel deconstruct paths:
/// <list type="bullet">
/// <item><c>/obj/structure/reagent_dispensers/cauldron/attackby</c>
/// (code/modules/reagents/reagent_dispenser.dm:691): a welder weld
/// (<c>WT.do_weld(user, src, 50, 1)</c>) dumps the reagents and drops 20 metal sheets.</item>
/// <item><c>/obj/structure/reagent_dispensers/cauldron/barrel/wood/attackby</c>
/// (code/modules/reagents/reagent_dispenser.dm:744): a crowbar pry
/// (<c>do_after(user, src, 50)</c>) dumps the reagents and drops 20 wood sheets, then
/// <c>..()</c> falls through to the welder→metal path above.</item>
/// </list>
/// Unlike <see cref="Content.Shared.Tools.Components.WeldableComponent"/>, this does
/// not toggle a welded state — it is a one-shot destructive deconstruct.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class WelderDeconstructibleComponent : Component
{
    /// <summary>
    /// The tool-keyed deconstruct paths. The first entry whose quality the used tool
    /// satisfies is run. Defaults to the cauldron/metal-barrel welder→steel path.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public List<ToolDeconstructEntry> Entries = new()
    {
        new ToolDeconstructEntry(),
    };
}

/// <summary>
/// A single tool-keyed deconstruct path: which tool quality drives it, how long the
/// do-after runs, how much fuel it consumes, and what stack it drops.
/// </summary>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class ToolDeconstructEntry
{
    /// <summary>
    /// The tool quality required to run this deconstruct path (a welder, a crowbar…).
    /// </summary>
    [DataField]
    public ProtoId<ToolQualityPrototype> Quality = "Welding";

    /// <summary>
    /// The do-after duration, in seconds. vg13 uses 50 deciseconds
    /// (do_weld(user, src, 50, 1) / do_after(user, src, 50)) = 5 s at the default speed.
    /// </summary>
    [DataField]
    public float Time = 5f;

    /// <summary>
    /// Tool fuel consumed by the deconstruct. vg13's welder weld costs 1 fuel; the
    /// crowbar pry costs none.
    /// </summary>
    [DataField]
    public float Fuel = 1f;

    /// <summary>
    /// The stack entity dropped on deconstruct. vg13's welder path spawns
    /// /obj/item/stack/sheet/metal (= SS14 steel); the wood barrel's crowbar path
    /// spawns /obj/item/stack/sheet/wood (= SS14 wood planks).
    /// </summary>
    [DataField]
    public EntProtoId Spawn = "SheetSteel1";

    /// <summary>
    /// How many sheets are dropped. vg13: new /obj/item/stack/sheet/...(loc, 20).
    /// </summary>
    [DataField]
    public int Amount = 20;
}

/// <summary>
/// Do-after raised on the entity when a deconstruct do-after finishes.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class WelderDeconstructDoAfterEvent : SimpleDoAfterEvent
{
}

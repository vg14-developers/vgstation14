using Content.Shared.DoAfter;
using Content.Shared.Tools;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._vg.Construction;

/// <summary>
/// Lets an entity be deconstructed with a welding tool: a single weld do-after
/// destroys the entity and spawns a stack of salvage in its place.
///
/// Ports vg13's cauldron welder-deconstruct path
/// (<c>/obj/structure/reagent_dispensers/cauldron/attackby</c>,
/// code/modules/reagents/reagent_dispenser.dm:691): on a successful weld the
/// structure dumps its reagents, is deleted, and drops 20 metal sheets.
/// Unlike <see cref="Content.Shared.Tools.Components.WeldableComponent"/>, this does
/// not toggle a welded state — it is a one-shot destructive deconstruct.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class WelderDeconstructibleComponent : Component
{
    /// <summary>
    /// The tool quality required to deconstruct (a welder).
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public ProtoId<ToolQualityPrototype> Quality = "Welding";

    /// <summary>
    /// The weld do-after duration, in seconds. vg13 uses 50 deciseconds
    /// (do_weld(user, src, 50, 1), tools.dm:343) = 5 s at weld_speed 1.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float WeldTime = 5f;

    /// <summary>
    /// Welder fuel consumed by the deconstruct (vg13 fuel_cost 1).
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float Fuel = 1f;

    /// <summary>
    /// The stack entity dropped on deconstruct.
    /// vg13 spawns /obj/item/stack/sheet/metal (= SS14 steel).
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public EntProtoId Spawn = "SheetSteel1";

    /// <summary>
    /// How many sheets are dropped. vg13: new /obj/item/stack/sheet/metal(loc, 20).
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public int Amount = 20;
}

/// <summary>
/// Do-after raised on the entity when the welder-deconstruct weld finishes.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class WelderDeconstructDoAfterEvent : SimpleDoAfterEvent
{
}

using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._vg.Furniture;

/// <summary>
/// A deployed furniture structure that a wrench turns back into a carryable "parts" item.
/// Mirrors vg13 <c>/obj/structure/rack/attackby</c>
/// (code/game/objects/structures/tables_racks.dm:840), where wrenching a rack calls
/// <c>destroy(TRUE)</c> and drops one <c>/obj/item/weapon/rack_parts</c>.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(DeployableFurnitureSystem))]
public sealed partial class DisassemblesIntoComponent : Component
{
    /// <summary>
    /// The parts-item prototype this structure drops when wrenched apart.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Parts;
}

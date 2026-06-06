using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._vg.Furniture;

/// <summary>
/// A carryable "parts" item that deploys into a furniture structure when used in hand.
/// Mirrors vg13 <c>/obj/item/weapon/rack_parts/attack_self</c>
/// (code/game/objects/items/weapons/table_rack_parts.dm:226), which immediately spawns the
/// structure on the user's tile and consumes the parts item.
/// </summary>
[RegisterComponent, NetworkedComponent]
[Access(typeof(DeployableFurnitureSystem))]
public sealed partial class DeployableFurnitureComponent : Component
{
    /// <summary>
    /// The structure prototype this parts item deploys into.
    /// </summary>
    [DataField(required: true)]
    public EntProtoId Structure;
}

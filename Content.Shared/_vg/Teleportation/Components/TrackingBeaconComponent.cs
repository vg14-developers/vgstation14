using Content.Shared._vg.Teleportation.Systems;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Teleportation.Components;

/// <summary>
/// Marks an item as a tracking beacon — a placeable destination that a teleporter hub pad
/// on the same <see cref="Frequency"/> can lock onto and teleport entities to.
/// Mirrors vg13 <c>/obj/item/beacon</c> (code/game/objects/items/beacon.dm:3): a portable
/// device that registers itself as an available teleporter destination on a radio frequency.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedTeleporterHubSystem))]
[AutoGenerateComponentState]
public sealed partial class TrackingBeaconComponent : Component
{
    /// <summary>
    /// The teleporter frequency this beacon broadcasts on. A hub pad only teleports to beacons
    /// whose frequency matches its own. vg13 default is 1459 (beacon.dm:8).
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Frequency = 1459;
}

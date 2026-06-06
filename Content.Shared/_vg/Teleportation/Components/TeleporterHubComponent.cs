using Content.Shared._vg.Teleportation.Systems;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Teleportation.Components;

/// <summary>
/// A teleporter hub pad: when <see cref="Engaged"/>, any mob or object that steps onto it is
/// teleported to a <see cref="TrackingBeaconComponent"/> on the same <see cref="Frequency"/>.
/// Mirrors vg13 <c>/obj/machinery/teleport/hub</c> (code/game/machinery/teleporter.dm:239),
/// whose <c>Crossed()</c> (teleporter.dm:307) teleports an entering atom to the locked
/// destination while the hub is engaged.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedTeleporterHubSystem))]
[AutoGenerateComponentState]
public sealed partial class TeleporterHubComponent : Component
{
    /// <summary>
    /// The teleporter frequency the pad locks onto. Only beacons on this frequency are valid
    /// destinations. vg13 default is 1459 (teleporter.dm:6).
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Frequency = 1459;

    /// <summary>
    /// Whether the pad is active. A disengaged pad never teleports, mirroring vg13's
    /// <c>engaged</c> gate in <c>Crossed()</c> (teleporter.dm:308). vg13 sets this from the
    /// linked station controller; here it is toggled by interacting with the pad directly.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Engaged;

    /// <summary>
    /// Sound played at both ends when an entity is teleported by the pad.
    /// </summary>
    [DataField]
    public SoundSpecifier TeleportSound = new SoundPathSpecifier("/Audio/Effects/teleport_departure.ogg");
}

/// <summary>
/// Appearance keys for the hub pad — drives the engaged/disengaged sprite, mirroring vg13's
/// <c>tele0</c>/<c>tele1</c> icon states (teleporter.dm:299).
/// </summary>
[Serializable, Robust.Shared.Serialization.NetSerializable]
public enum TeleporterHubVisuals : byte
{
    Engaged,
}

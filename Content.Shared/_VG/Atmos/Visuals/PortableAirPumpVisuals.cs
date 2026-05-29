using Robust.Shared.Serialization;

namespace Content.Shared._VG.Atmos.Visuals;

/// <summary>
/// Appearance keys for portable air pumps.
/// Mirrors vg13 /obj/machinery/portable_atmospherics/pump visual states
/// (psiphon on/off base, siphon-open holding overlay, siphon-connector port overlay).
/// </summary>
[Serializable, NetSerializable]
public enum PortableAirPumpVisuals : byte
{
    /// <summary>Bool — true when the pump is actively moving gas.</summary>
    IsRunning,

    /// <summary>Bool — true when anchored over a connector port and venting into the pipe net.</summary>
    IsDraining,

    /// <summary>Bool — true when a gas tank is inserted in the holding slot.</summary>
    IsHolding,

    /// <summary>Bool — true when pumping internal → environment (pressurizing). Exposed for UI/examine; vg13 art has no directional sprite.</summary>
    IsReleasing,
}

using Robust.Shared.Serialization;

namespace Content.Shared._VG.Atmos.Visuals;

/// <summary>
/// Appearance keys for portable air pumps.
/// Mirrors vg13 /obj/machinery/portable_atmospherics/powered/pump visual states.
/// </summary>
[Serializable, NetSerializable]
public enum PortableAirPumpVisuals : byte
{
    /// <summary>Bool — true when internal reservoir is at its maximum pressure (siphoning mode).</summary>
    IsFull,

    /// <summary>Bool — true when the pump is actively moving gas.</summary>
    IsRunning,

    /// <summary>Bool — true when anchored over a connector port and venting into the pipe net.</summary>
    IsDraining,

    /// <summary>Bool — true when pumping internal → environment (pressurizing the tile).</summary>
    IsReleasing,
}

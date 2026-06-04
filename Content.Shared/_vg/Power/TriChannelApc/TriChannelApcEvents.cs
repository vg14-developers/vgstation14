namespace Content.Shared._vg.Power.TriChannelApc;

/// <summary>
/// Raised on a <see cref="TriChannelApcComponent"/> entity when any of its
/// power channels changes powered/unpowered state. Ports the vg13
/// <c>/area/proc/power_change</c> callback (<c>code/game/area/areas.dm:382-387</c>),
/// which vg13 fires after an APC re-evaluates its channels so every machine in
/// the area can reverify its power status. Subscribers play the role of the
/// vg13 <c>for(var/obj/machinery/M in src) M.power_change()</c> loop.
/// </summary>
[ByRefEvent]
public readonly record struct TriChannelPowerChangedEvent(
    bool PowerEquip,
    bool PowerLight,
    bool PowerEnviron);

using Robust.Shared.GameObjects;

namespace Content.Shared._vg.Power.TriChannelApc;

/// <summary>
/// Raised (directed) on a <see cref="TriChannelApcComponent"/> entity when any of
/// its power channels changes powered/unpowered state. Ports the vg13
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

/// <summary>
/// Broadcast companion to <see cref="TriChannelPowerChangedEvent"/>. vg13's
/// <c>/area/proc/power_change</c> loops over <c>for(var/obj/machinery/M in src)
/// M.power_change()</c> (<c>areas.dm:383-384</c>) so every machine in the area
/// re-checks its power. SS14 has no per-area machine list, so the APC broadcasts
/// this event (carrying its uid + the new channel states) and the machine-side
/// responder (<c>TriChannelPowerResponderComponent</c>) reacts — the minimal
/// faithful analog of the per-machine <c>power_change()</c> loop.
/// </summary>
[ByRefEvent]
public readonly record struct TriChannelMachinePowerChangedEvent(
    EntityUid Apc,
    bool PowerEquip,
    bool PowerLight,
    bool PowerEnviron);

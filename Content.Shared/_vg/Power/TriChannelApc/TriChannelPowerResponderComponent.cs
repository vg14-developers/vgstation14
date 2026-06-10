using Robust.Shared.GameStates;

namespace Content.Shared._vg.Power.TriChannelApc;

/// <summary>
/// Machine-side responder for the vg13 per-area power model. Ports the base
/// machine callback <c>/obj/machinery/proc/power_change()</c>
/// (<c>code/game/machinery/machinery.dm:398-413</c>): when the area's power on a
/// machine's channel changes, the machine re-checks its channel and flips its
/// <c>NOPOWER</c> stat flag (and, in vg13, its auto-lights). vg13 calls this on
/// every machine in the area from <c>/area/proc/power_change</c>
/// (<c>areas.dm:383-384</c>); SS14 has no per-area machine list, so a machine
/// carrying this component instead reacts to the broadcast
/// <see cref="TriChannelMachinePowerChangedEvent"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class TriChannelPowerResponderComponent : Component
{
    /// <summary>
    /// The power channel this machine draws from. vg13 <c>power_channel</c>
    /// defaults to <c>EQUIP</c> for a base machine (machinery.dm var, used by
    /// <c>powered(power_channel)</c> at machinery.dm:399).
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public PowerChannel Channel = PowerChannel.Equip;

    /// <summary>
    /// Mirror of the vg13 <c>NOPOWER</c> stat bit for this machine: true when the
    /// last power-change left this machine's channel unpowered. vg13 sets
    /// <c>stat |= NOPOWER</c> / clears it in <c>power_change()</c>
    /// (machinery.dm:400, 410). Starts unpowered until the first drive arrives.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadWrite)]
    public bool NoPower = true;
}

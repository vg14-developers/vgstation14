using Robust.Shared.GameObjects;

namespace Content.Shared._vg.Power.TriChannelApc;

/// <summary>
/// Machine-side responder for the vg13 per-area power model. Ports
/// <c>/obj/machinery/proc/power_change()</c>
/// (<c>code/game/machinery/machinery.dm:398-413</c>): when an APC's channels
/// change, each machine on the affected channel re-checks its power and flips its
/// <c>NOPOWER</c> stat bit. vg13 drives this from
/// <c>/area/proc/power_change</c>'s <c>for(var/obj/machinery/M in src)
/// M.power_change()</c> loop (<c>areas.dm:383-384</c>); SS14 has no per-area
/// machine list, so responders react to the broadcast
/// <see cref="TriChannelMachinePowerChangedEvent"/> the APC raises.
/// </summary>
public sealed class TriChannelPowerResponderSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TriChannelMachinePowerChangedEvent>(OnAreaPowerChanged);
    }

    private void OnAreaPowerChanged(ref TriChannelMachinePowerChangedEvent ev)
    {
        // vg13 areas.dm:383-384: the area calls power_change() on every machine in
        // it. SS14 has no /area machine list, so we walk the responders and apply
        // the vg13 per-machine power_change() to each.
        var query = EntityQueryEnumerator<TriChannelPowerResponderComponent>();
        while (query.MoveNext(out var uid, out var responder))
        {
            ApplyPowerChange((uid, responder), ev.PowerEquip, ev.PowerLight, ev.PowerEnviron);
        }
    }

    /// <summary>
    /// vg13 <c>/obj/machinery/proc/power_change()</c> (machinery.dm:398-413):
    /// re-check the machine's channel and set/clear its <c>NOPOWER</c> stat bit.
    /// We faithfully port the stat flip (machinery.dm:399-400, 409-410); the
    /// auto-lights branch (machinery.dm:402-407, 412-414) is SS14's existing
    /// powered-light handling, not part of this minimal responder.
    /// </summary>
    public void ApplyPowerChange(Entity<TriChannelPowerResponderComponent> ent, bool equip, bool light, bool environ)
    {
        // vg13 powered(power_channel) (machinery.dm:399): does the area have power
        // on this machine's channel?
        var powered = ent.Comp.Channel switch
        {
            PowerChannel.Equip => equip,
            PowerChannel.Light => light,
            PowerChannel.Environ => environ,
            _ => false,
        };

        var noPower = !powered;
        if (ent.Comp.NoPower == noPower)
            return;

        // vg13: stat &= ~NOPOWER on power, stat |= NOPOWER otherwise.
        ent.Comp.NoPower = noPower;
        Dirty(ent);

        var ev = new TriChannelMachinePowerStateChangedEvent(noPower);
        RaiseLocalEvent(ent, ref ev);
    }
}

/// <summary>
/// Raised on a machine carrying <see cref="TriChannelPowerResponderComponent"/>
/// when its <c>NOPOWER</c> state flips. Lets a machine's own logic (icons,
/// operation) react, standing in for the icon/operation updates vg13's
/// <c>power_change()</c> performs after the stat flip
/// (<c>machinery.dm:402-414</c>).
/// </summary>
[ByRefEvent]
public readonly record struct TriChannelMachinePowerStateChangedEvent(bool NoPower);

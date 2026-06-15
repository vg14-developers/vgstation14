namespace Content.Shared._vg.Power.TriChannelApc;

/// <summary>
/// Ports the vg13 per-area tri-channel power procs onto the SS14
/// <see cref="TriChannelApcComponent"/>. Each public method maps 1:1 onto a
/// vg13 <c>/area</c> proc; the citation is on the method.
/// </summary>
public sealed class TriChannelApcSystem : EntitySystem
{
    /// <summary>
    /// vg13 <c>/area/proc/powered(chan)</c> (areas.dm:363-379). Returns true if
    /// the area has power to the given channel. Honours <c>requires_power</c> and
    /// <c>always_unpowered</c> exactly as vg13 does (areas.dm:367-370).
    /// </summary>
    public bool Powered(Entity<TriChannelApcComponent> ent, PowerChannel chan)
    {
        var comp = ent.Comp;
        if (!comp.RequiresPower)
            return true;
        if (comp.AlwaysUnpowered)
            return false;

        return chan switch
        {
            PowerChannel.Equip => comp.PowerEquip,
            PowerChannel.Light => comp.PowerLight,
            PowerChannel.Environ => comp.PowerEnviron,
            _ => false,
        };
    }

    /// <summary>
    /// vg13 <c>/area/proc/usage(chan)</c> (areas.dm:389-405). Returns the live
    /// used draw for a channel, the sum across all channels for
    /// <see cref="PowerChannel.Total"/>, or the static baseline for the
    /// <c>Static*</c> pseudo-channels.
    /// </summary>
    public float Usage(Entity<TriChannelApcComponent> ent, PowerChannel chan)
    {
        var comp = ent.Comp;
        return chan switch
        {
            PowerChannel.Light => comp.UsedLight,
            PowerChannel.Equip => comp.UsedEquip,
            PowerChannel.Environ => comp.UsedEnviron,
            PowerChannel.Total => comp.UsedLight + comp.UsedEquip + comp.UsedEnviron,
            PowerChannel.StaticEquip => comp.StaticEquip,
            PowerChannel.StaticLight => comp.StaticLight,
            PowerChannel.StaticEnviron => comp.StaticEnviron,
            _ => 0f,
        };
    }

    /// <summary>
    /// vg13 <c>/area/proc/use_power(amount, chan)</c> (areas.dm:420-426). Adds an
    /// amount of draw to a live used-channel accumulator.
    /// </summary>
    public void UsePower(Entity<TriChannelApcComponent> ent, float amount, PowerChannel chan)
    {
        var comp = ent.Comp;
        switch (chan)
        {
            case PowerChannel.Equip:
                comp.UsedEquip += amount;
                break;
            case PowerChannel.Light:
                comp.UsedLight += amount;
                break;
            case PowerChannel.Environ:
                comp.UsedEnviron += amount;
                break;
        }
    }

    /// <summary>
    /// vg13 <c>/area/proc/addStaticPower(value, powerchannel)</c>
    /// (areas.dm:407-413). Adds a constant-draw baseline to a static channel.
    /// vg13 keys this on the <c>STATIC_*</c> channel values.
    /// </summary>
    public void AddStaticPower(Entity<TriChannelApcComponent> ent, float value, PowerChannel staticChannel)
    {
        var comp = ent.Comp;
        switch (staticChannel)
        {
            case PowerChannel.StaticEquip:
                comp.StaticEquip += value;
                break;
            case PowerChannel.StaticLight:
                comp.StaticLight += value;
                break;
            case PowerChannel.StaticEnviron:
                comp.StaticEnviron += value;
                break;
        }
    }

    /// <summary>
    /// vg13 <c>/area/proc/clear_usage()</c> (areas.dm:415-418). Zeroes the live
    /// used-channel accumulators (called once per APC tick before re-summing).
    /// </summary>
    public void ClearUsage(Entity<TriChannelApcComponent> ent)
    {
        var comp = ent.Comp;
        comp.UsedEquip = 0f;
        comp.UsedLight = 0f;
        comp.UsedEnviron = 0f;
    }

    /// <summary>
    /// Ports the vg13 APC's <c>/obj/machinery/power/apc/proc/update()</c>
    /// channel-drive (apc.dm:902-916): given each channel's
    /// <see cref="ApcChannelStatus"/>, the area is powered on that channel only
    /// when the status is strictly greater than 1 (On or AutoOn), and an
    /// unpowered/shorted APC forces every channel off. After applying the new
    /// state it snapshots the previous values into <c>old_power_*</c> and fires
    /// <see cref="TriChannelPowerChangedEvent"/> (the vg13
    /// <c>this_area.power_change()</c> call) when anything changed.
    /// </summary>
    /// <param name="operating">vg13 APC <c>operating</c> flag.</param>
    /// <param name="shorted">vg13 APC <c>shorted</c> flag.</param>
    public void SetChannelStatuses(
        Entity<TriChannelApcComponent> ent,
        ApcChannelStatus equip,
        ApcChannelStatus light,
        ApcChannelStatus environ,
        bool operating = true,
        bool shorted = false)
    {
        var comp = ent.Comp;

        bool newEquip, newLight, newEnviron;
        if (operating && !shorted)
        {
            // vg13 apc.dm:907-909 — power_* = (channel > 1).
            newEquip = (byte)equip > 1;
            newLight = (byte)light > 1;
            newEnviron = (byte)environ > 1;
        }
        else
        {
            // vg13 apc.dm:911-913 — all off when not operating or shorted.
            newEquip = false;
            newLight = false;
            newEnviron = false;
        }

        SetPower(ent, newEquip, newLight, newEnviron);
    }

    /// <summary>
    /// Sets the three channel powered flags, snapshotting the previous values
    /// into <c>old_power_*</c>, and fires the power-change callback if any
    /// channel flipped. This is the union of the vg13 APC channel write
    /// (apc.dm:906-916) and <c>/area/proc/power_change()</c> (areas.dm:382-387):
    /// vg13 always recorded <c>old_power_*</c> in the power-failure path
    /// (power_failure.dm:32-34) and reverified machinery on power_change.
    /// </summary>
    public void SetPower(Entity<TriChannelApcComponent> ent, bool equip, bool light, bool environ)
    {
        var comp = ent.Comp;

        var changed = comp.PowerEquip != equip
                      || comp.PowerLight != light
                      || comp.PowerEnviron != environ;

        comp.OldPowerEquip = comp.PowerEquip;
        comp.OldPowerLight = comp.PowerLight;
        comp.OldPowerEnviron = comp.PowerEnviron;

        comp.PowerEquip = equip;
        comp.PowerLight = light;
        comp.PowerEnviron = environ;

        Dirty(ent);

        if (changed)
            PowerChange(ent);
    }

    /// <summary>
    /// vg13 <c>/area/proc/power_change()</c> (areas.dm:382-387). Fires the
    /// callback that lets every machine in the area reverify its power status.
    /// In SS14 the per-area machine loop is replaced by two raises: a directed
    /// <see cref="TriChannelPowerChangedEvent"/> on the APC (for systems watching
    /// a specific APC), and a broadcast <see cref="TriChannelMachinePowerChangedEvent"/>
    /// that the machine-side responder
    /// (<see cref="TriChannelPowerResponderSystem"/>) reacts to, standing in for
    /// vg13's <c>for(var/obj/machinery/M in src) M.power_change()</c>.
    /// </summary>
    public void PowerChange(Entity<TriChannelApcComponent> ent)
    {
        var ev = new TriChannelPowerChangedEvent(ent.Comp.PowerEquip, ent.Comp.PowerLight, ent.Comp.PowerEnviron);
        RaiseLocalEvent(ent, ref ev);

        var machineEv = new TriChannelMachinePowerChangedEvent(
            ent.Owner, ent.Comp.PowerEquip, ent.Comp.PowerLight, ent.Comp.PowerEnviron);
        RaiseLocalEvent(ref machineEv);
    }
}

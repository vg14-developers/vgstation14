using Content.Server.Power.Components;
using Content.Shared._vg.Power.TriChannelApc;
using Content.Shared.Power;
using Robust.Shared.GameObjects;

namespace Content.Server._vg.Power.TriChannelApc;

/// <summary>
/// Wires the additive <see cref="TriChannelApcComponent"/> onto a live SS14 APC
/// so the tri-channel model is driven in a normal round, not only via
/// <c>AddComponent</c>. Ports the vg13 APC charge ladder
/// (<c>/obj/machinery/power/apc/proc/process_autoset</c>, apc.dm:1287-1331),
/// which sets each channel's <see cref="ApcChannelStatus"/> from the cell's
/// charge fraction and then calls the APC's <c>update()</c> (apc.dm:902-916) to
/// push the channel states onto the area and fire <c>power_change()</c>.
/// </summary>
/// <remarks>
/// The vg13 ladder runs inside the APC's 2 s <c>process()</c> tick. SS14 has no
/// per-area object and the APC's power state is the SS14 <c>ApcComponent</c>
/// battery, so this bridge fires off the battery's
/// <see cref="ChargeChangedEvent"/> (which carries the charge fraction the
/// ladder gates on) and on <see cref="MapInitEvent"/> so a freshly-spawned or
/// mapped APC starts in the correct state. <c>operating</c> maps to the APC's
/// <c>MainBreakerEnabled</c>; SS14 has no <c>shorted</c> APC concept, so it is
/// always false here. The <c>longtermpower</c> hysteresis (apc.dm:1288-1291),
/// which only smooths the &lt;15 % / &lt;30 % transitions, is surfaced as an
/// explicit divergence in the PR body rather than ported, because SS14's
/// event-driven (non-2 s-tick) charge updates have no equivalent tick counter.
/// </remarks>
public sealed partial class TriChannelApcDriverSystem : EntitySystem
{
    [Dependency] private TriChannelApcSystem _triApc = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TriChannelApcComponent, ChargeChangedEvent>(OnChargeChanged);
        SubscribeLocalEvent<TriChannelApcComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<TriChannelApcComponent> ent, ref MapInitEvent args)
    {
        Drive(ent);
    }

    private void OnChargeChanged(Entity<TriChannelApcComponent> ent, ref ChargeChangedEvent args)
    {
        // Use the fraction the event already carries when it is meaningful, else
        // fall back to reading the APC's battery directly in Drive().
        var percent = args.MaxCharge > 0 ? args.CurrentCharge / args.MaxCharge : 0f;
        Drive(ent, percent);
    }

    /// <summary>
    /// Runs the vg13 process_autoset charge ladder (apc.dm:1294-1321) for the
    /// given charge fraction, then drives the area channels through
    /// <see cref="TriChannelApcSystem.SetChannelStatuses"/> (the vg13
    /// <c>update()</c>, apc.dm:902-916).
    /// </summary>
    /// <param name="percentOverride">
    /// Charge fraction (0..1). When null the value is read from the APC's
    /// battery / power-network-battery, mirroring vg13's <c>cell.percent()</c>.
    /// </param>
    public void Drive(Entity<TriChannelApcComponent> ent, float? percentOverride = null)
    {
        var operating = true;
        if (TryComp(ent, out ApcComponent? apc))
            operating = apc.MainBreakerEnabled; // vg13 APC `operating`.

        var percent = percentOverride ?? GetChargeFraction(ent);

        // vg13 process_autoset (apc.dm:1294-1321): the cell-charge ladder decides each
        // channel's AUTO target (on/off). Manual On/Off settings ignore the ladder —
        // vg13 autoset only adjusts AUTO channels — while AUTO settings follow it.
        bool autoEquipOn, autoLightOn, autoEnvironOn;
        if (percent <= 0f)
        {
            // <=0 charge: all auto channels off (apc.dm:1295-1299).
            autoEquipOn = false;
            autoLightOn = false;
            autoEnvironOn = false;
        }
        else if (percent < 0.15f)
        {
            // <15%: equipment + lighting off, environ on (apc.dm:1301-1306).
            autoEquipOn = false;
            autoLightOn = false;
            autoEnvironOn = true;
        }
        else if (percent < 0.30f)
        {
            // <30%: equipment off, lighting + environ on (apc.dm:1308-1313).
            autoEquipOn = false;
            autoLightOn = true;
            autoEnvironOn = true;
        }
        else
        {
            // >=30%: everything can be on (apc.dm:1315-1319).
            autoEquipOn = true;
            autoLightOn = true;
            autoEnvironOn = true;
        }

        var equip = ResolveStatus(ent.Comp.EquipSetting, autoEquipOn);
        var light = ResolveStatus(ent.Comp.LightSetting, autoLightOn);
        var environ = ResolveStatus(ent.Comp.EnvironSetting, autoEnvironOn);

        // vg13 update() (apc.dm:902-916): push channel statuses onto the area and
        // fire power_change() when anything flipped. shorted has no SS14 analog.
        _triApc.SetChannelStatuses(ent, equip, light, environ, operating: operating, shorted: false);
    }

    /// <summary>
    /// Resolves a player setting against the charge-ladder auto target: manual On/Off
    /// pass through unchanged; an AUTO setting becomes AutoOn/AutoOff per the ladder.
    /// Mirrors vg13 process_autoset only adjusting AUTO channels (apc.dm:1287-1331).
    /// </summary>
    private static ApcChannelStatus ResolveStatus(ApcChannelStatus setting, bool autoOn)
    {
        return setting switch
        {
            ApcChannelStatus.On => ApcChannelStatus.On,
            ApcChannelStatus.Off => ApcChannelStatus.Off,
            _ => autoOn ? ApcChannelStatus.AutoOn : ApcChannelStatus.AutoOff,
        };
    }

    private float GetChargeFraction(EntityUid uid)
    {
        // The APC always carries a PowerNetworkBatteryComponent (apc.yml); its
        // NetworkBattery is the pow3r-side mirror of the cell vg13 reads with
        // cell.percent(). Anything else is unpowered as far as the ladder cares.
        if (TryComp(uid, out PowerNetworkBatteryComponent? netBattery))
        {
            var battery = netBattery.NetworkBattery;
            return battery.Capacity > 0 ? battery.CurrentStorage / battery.Capacity : 0f;
        }

        return 1f;
    }
}

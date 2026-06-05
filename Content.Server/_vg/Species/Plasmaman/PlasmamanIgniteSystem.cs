using Content.Server.Atmos.EntitySystems;
using Content.Server.Popups;
using Content.Server.Temperature.Systems;
using Content.Shared._vg.Species.Plasmaman;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Temperature.Components;

namespace Content.Server._vg.Species.Plasmaman;

/// <summary>
/// Runs the full vg13 <c>/datum/species/plasmaman/handle_environment</c>
/// (code/modules/mob/living/carbon/human/species/plasmaman.dm:58-76) every tick.
/// When the plasmaman is NOT sealed inside both a <c>CONTAINPLASMAMAN</c> suit
/// and helmet and the surrounding oxygen fraction is at least
/// <c>OXYCONCEN_PLASMEN_IGNITION</c> (1%, life.dm:6), it bursts into flame. When
/// it IS sealed, the suit instead auto-extinguishes the wearer and regulates its
/// body temperature toward T0C+37 (=310.15 K) — vg13's sealed branch calling
/// <c>Extinguish</c> / <c>regulate_temp_of_wearer</c> (plasmamen.dm:23-36).
/// </summary>
public sealed partial class PlasmamanIgniteSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private TemperatureSystem _temperature = default!;

    /// <summary>
    /// How often the atmosphere check runs. vg13 evaluates this every life tick
    /// (~2 s); a one-second cadence keeps the response prompt without churning.
    /// </summary>
    private const float UpdateInterval = 1f;
    private float _timer;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        _timer += frameTime;
        if (_timer < UpdateInterval)
            return;
        _timer -= UpdateInterval;

        var query = EntityQueryEnumerator<PlasmamanComponent, FlammableComponent>();
        while (query.MoveNext(out var uid, out var plasmaman, out var flammable))
        {
            if (_mobState.IsDead(uid))
                continue;

            // vg13 handle_environment: while sealed, the suit extinguishes the
            // wearer and regulates its body temperature instead of igniting it
            // (plasmaman.dm:69-76, calling Extinguish / regulate_temp_of_wearer).
            if (IsSealed(uid))
            {
                RegulateSealed(uid, plasmaman, flammable);
                continue;
            }

            var mixture = _atmosphere.GetContainingMixture(uid, excite: true);
            if (mixture == null || mixture.TotalMoles <= 0f)
                continue;

            var oxygenFraction = mixture.GetMoles(Gas.Oxygen) / mixture.TotalMoles;
            if (oxygenFraction < plasmaman.OxygenIgnitionFraction)
                continue;

            if (!flammable.OnFire)
                _popup.PopupEntity(Loc.GetString("plasmaman-ignite-self"), uid, uid);

            _flammable.AdjustFireStacks(uid, plasmaman.IgnitionFireStacks, flammable, ignite: true);
        }
    }

    /// <summary>
    /// Sealed branch of vg13 handle_environment (plasmaman.dm:69-76): the suit
    /// extinguishes the wearer if it is on fire, otherwise nudges its body
    /// temperature toward T0C+37 (=310.15 K) by up to ±5 K per tick.
    /// </summary>
    private void RegulateSealed(EntityUid uid, PlasmamanComponent plasmaman, FlammableComponent flammable)
    {
        if (flammable.OnFire)
        {
            _popup.PopupEntity(Loc.GetString("plasmaman-suit-extinguish"), uid, uid);
            _flammable.Extinguish(uid, flammable);
            return;
        }

        if (!TryComp<TemperatureComponent>(uid, out var temperature))
            return;

        var current = temperature.CurrentTemperature;
        var target = plasmaman.RegulatedBodyTemperature;
        var step = plasmaman.TemperatureRegulationStep;

        if (MathF.Abs(current - target) <= step)
        {
            if (current != target)
                _temperature.ForceChangeTemperature(uid, target, temperature);
            return;
        }

        var next = current < target ? current + step : current - step;
        _temperature.ForceChangeTemperature(uid, next, temperature);
    }

    /// <summary>
    /// A plasmaman is sealed only when both an outer-clothing item and a head
    /// item carrying <see cref="PlasmamanContainmentComponent"/> are worn, per
    /// the dual <c>CONTAINPLASMAMAN</c> check in vg13
    /// (plasmaman.dm:61 — <c>wear_suit</c> and <c>head</c>).
    /// </summary>
    private bool IsSealed(EntityUid uid)
    {
        return SlotContains(uid, "outerClothing") && SlotContains(uid, "head");
    }

    private bool SlotContains(EntityUid uid, string slot)
    {
        return _inventory.TryGetSlotEntity(uid, slot, out var item)
            && HasComp<PlasmamanContainmentComponent>(item.Value);
    }
}

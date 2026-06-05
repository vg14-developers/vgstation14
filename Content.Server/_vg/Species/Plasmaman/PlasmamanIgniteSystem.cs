using Content.Server.Atmos.EntitySystems;
using Content.Server.Popups;
using Content.Shared._vg.Species.Plasmaman;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Timing;

namespace Content.Server._vg.Species.Plasmaman;

/// <summary>
/// Bursts a plasmaman into flame while it is exposed to an oxygen-bearing
/// atmosphere and not sealed inside a containment suit and helmet.
/// Mirrors vg13 <c>/datum/species/plasmaman/handle_environment</c>
/// (code/modules/mob/living/carbon/human/species/plasmaman.dm:58): if the
/// plasmaman is not wearing both a <c>CONTAINPLASMAMAN</c> suit and helmet and
/// the surrounding oxygen fraction is at least <c>OXYCONCEN_PLASMEN_IGNITION</c>
/// (1%), it ignites.
/// </summary>
public sealed class PlasmamanIgniteSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmosphere = default!;
    [Dependency] private FlammableSystem _flammable = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;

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

            if (IsSealed(uid))
                continue;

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

#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Power.Components;
using Content.Shared.PowerCell;
using Content.Shared.Whitelist;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the wall-mounted defibrillator recharger.
/// vg13 parity port of /obj/machinery/recharger/defibcharger/wallcharger
/// (code/game/machinery/defibcharger.dm:1). vg13 refills a defib's discrete `charges`
/// pool; SS14 defibs store energy in a power cell, so the SS14 form is a wall recharger
/// that refills the inserted defibrillator's cell via the existing Charger system.
/// </summary>
[TestFixture]
[TestOf(typeof(ChargerComponent))]
public sealed class DefibrillatorRechargerTest : GameTest
{
    private const string RechargerId = "WallDefibrillatorRecharger";
    private const string SlotId = "charger_slot";

    [Test]
    public async Task DefibrillatorRechargerSpawnsAsAWallChargerForDefibs()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(RechargerId);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "WallDefibrillatorRecharger should spawn.");

            Assert.That(SEntMan.TryGetComponent<ChargerComponent>(uid, out var charger), Is.True,
                "Defib recharger must carry a Charger so it draws area power and refills the inserted device.");
            Assert.That(charger!.SlotId, Is.EqualTo(SlotId),
                "Charger should drive the charger_slot container shared with the upstream item rechargers.");
            Assert.That(charger.ChargeRate, Is.GreaterThan(0f),
                "Charger must have a positive charge rate to refill defibrillators (defibcharger.dm:38).");

            // It is a wall mount, matching vg13's wall-mounted defibcharger and the
            // upstream WallWeaponCapacitorRecharger it is modelled on.
            Assert.That(SEntMan.HasComponent<Content.Shared.Wall.WallMountComponent>(uid), Is.True,
                "Defib recharger must be a WallMount so it is interactable while anchored to a wall.");

            // It draws station/area power through an APC receiver like every other recharger.
            Assert.That(SEntMan.HasComponent<Content.Server.Power.Components.ApcPowerReceiverComponent>(uid), Is.True,
                "Defib recharger must carry an ApcPowerReceiver to draw area power (defibcharger.dm:1 draws APC power).");
        });
    }

    [Test]
    public async Task DefibrillatorRechargerWhitelistAcceptsDefibsAndRejectsOthers()
    {
        EntityUid recharger = default;
        EntityUid defib = default;
        EntityUid notDefib = default;

        await Server.WaitPost(() =>
        {
            recharger = SSpawn(RechargerId);
            defib = SSpawn("Defibrillator");
            notDefib = SSpawn("PowerCellMedium"); // a loose cell, not a defib
        });

        await Server.WaitAssertion(() =>
        {
            var slots = SEntMan.System<ItemSlotsSystem>();
            Assert.That(slots.TryGetSlot(recharger, SlotId, out var slot), Is.True,
                "Defib recharger must expose the charger_slot item slot.");

            var whitelistSys = SEntMan.System<EntityWhitelistSystem>();
            Assert.That(whitelistSys.IsWhitelistPass(slot!.Whitelist, defib), Is.True,
                "A defibrillator should pass the recharger's whitelist (defibcharger.dm:122 accepts defibrillators).");
            Assert.That(whitelistSys.IsWhitelistPass(slot.Whitelist, notDefib), Is.False,
                "A non-defibrillator (loose cell) must be rejected (defibcharger.dm:131 'isn't a defibrillator, it won't fit').");
        });
    }

    [Test]
    public async Task DefibrillatorRechargerChargesAnInsertedDefibsCell()
    {
        EntityUid recharger = default;
        EntityUid defib = default;

        await Server.WaitPost(() =>
        {
            recharger = SSpawn(RechargerId);
            defib = SSpawn("Defibrillator");
        });

        await Server.WaitAssertion(() =>
        {
            var charger = SEntMan.GetComponent<ChargerComponent>(recharger);

            // Force the charger powered/anchored gate open: the wall recharger is non-portable, so
            // OnRefreshChargeRate requires it to be powered. Make it portable for the duration of
            // this assertion so the test does not need a full APC power net, while still proving
            // the charge rate flows into the inserted defib's cell battery.
            charger.Portable = true;

            var container = SEntMan.System<SharedContainerSystem>();
            Assert.That(container.Insert(defib, container.EnsureContainer<ContainerSlot>(recharger, SlotId)), Is.True,
                "A defibrillator should insert into the recharger's charger_slot.");

            // The recharger drives the inserted device's *cell* battery, not the device entity.
            var powerCell = SEntMan.System<PowerCellSystem>();
            Assert.That(powerCell.TryGetBatteryFromEntityOrSlot(defib, out var battery), Is.True,
                "The defibrillator carries a power cell whose battery the recharger refills.");

            var batterySys = SEntMan.System<Content.Shared.Power.EntitySystems.SharedBatterySystem>();
            var rate = batterySys.RefreshChargeRate(battery!.Value.AsNullable());

            Assert.That(rate, Is.EqualTo(charger.ChargeRate).Within(0.001f),
                "Inserting a defib should raise its cell's charge rate to the charger's ChargeRate so it refills over time.");
        });
    }
}

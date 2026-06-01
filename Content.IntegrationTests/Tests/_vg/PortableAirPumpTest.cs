#nullable enable
using System.Linq;
using Content.Client.Clickable;
using Content.Client.Interactable.Components;
using Content.IntegrationTests.Fixtures;
using Content.Server._vg.Atmos.Portable;
using Content.Shared._vg.Atmos.Portable;
using Content.Shared._vg.Atmos.Visuals;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.NodeContainer;
using Content.Shared.PowerCell;
using Content.Shared.PowerCell.Components;
using Content.Shared.Research.Prototypes;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the portable air pump (issue #41).
/// Verifies the entity spawns with the expected atmos/power wiring, defaults to
/// pressurize mode, and toggles direction/power through its alt-verbs.
/// </summary>
[TestFixture]
[TestOf(typeof(PortableAirPumpComponent))]
public sealed class PortableAirPumpTest : GameTest
{
    [Test]
    public async Task PortableAirPumpSpawnsWithExpectedComponents()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("PortableAirPump");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "PortableAirPump should spawn.");

            Assert.That(SEntMan.TryGetComponent<PortableAirPumpComponent>(uid, out var pump), Is.True,
                "PortableAirPump should carry PortableAirPumpComponent.");

            Assert.That(SEntMan.HasComponent<AtmosDeviceComponent>(uid), Is.True,
                "Pump must be an atmos device to receive AtmosDeviceUpdateEvent ticks.");

            Assert.That(SEntMan.HasComponent<NodeContainerComponent>(uid), Is.True,
                "Pump must carry a NodeContainer so it can attach to a floor connector port.");

            Assert.That(pump!.PortName, Is.EqualTo("port"),
                "Pump's pipe-node key must match the NodeContainer prototype entry.");
        });
    }

    [Test]
    public async Task PortableAirPumpDefaultsToPressurizingAtOneAtmosphere()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("PortableAirPump");
        });

        await Server.WaitAssertion(() =>
        {
            var pump = SEntMan.GetComponent<PortableAirPumpComponent>(uid);
            Assert.That(pump.Direction, Is.EqualTo(PortableAirPumpDirection.Releasing),
                "Newly spawned pumps should start in pressurize mode (vg13 default).");
            Assert.That(pump.TargetPressure, Is.EqualTo(Atmospherics.OneAtmosphere).Within(0.001f),
                "Default target pressure should be one atmosphere.");
            Assert.That(pump.Enabled, Is.False,
                "Default Enabled should be false so a freshly built pump stays switched off until a tech turns it on.");
            Assert.That(pump.Air.Volume, Is.GreaterThan(0f),
                "Internal reservoir must declare a non-zero volume in its prototype.");
            Assert.That(pump.Air.TotalMoles, Is.GreaterThan(0f),
                "Reservoir must come pre-filled so first-use pressurize mode actually moves gas.");
            Assert.That(pump.Air.Temperature, Is.GreaterThan(0f),
                "Reservoir temperature must be > 0 so pump math doesn't divide by zero.");
        });
    }

    [Test]
    public async Task PortableAirPumpPreFillPressureIsWithinOperatingRange()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("PortableAirPump");
        });

        await Server.WaitAssertion(() =>
        {
            var pump = SEntMan.GetComponent<PortableAirPumpComponent>(uid);

            // Pre-fill should sit at or below MaxPressure so siphon mode can still add to it,
            // and well above 1 atm so release mode can immediately do useful work.
            Assert.That(pump.Air.Pressure, Is.LessThanOrEqualTo(pump.MaxPressure + 1f),
                "Pre-fill must not exceed MaxPressure (siphon mode would refuse to add gas).");
            Assert.That(pump.Air.Pressure, Is.GreaterThan(Atmospherics.OneAtmosphere),
                "Pre-fill must sit above the default target pressure so first-use release works.");
        });
    }

    [Test]
    public async Task PortableAirPumpExposesDirectionAndPowerVerbs()
    {
        EntityUid pump = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            user = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            var verbSystem = SEntMan.System<SharedVerbSystem>();
            var verbs = verbSystem.GetLocalVerbs(pump, user, typeof(AlternativeVerb), force: true);

            Assert.That(verbs, Is.Not.Empty,
                "Portable air pump should expose alt-verbs for power and direction.");

            // Two verbs expected: toggle power, toggle direction. Order isn't load-bearing.
            Assert.That(verbs.Count, Is.GreaterThanOrEqualTo(2),
                "Portable air pump should expose at least the power and direction verbs.");
        });
    }

    [Test]
    public async Task PortableAirPumpDirectionToggleSwapsModeAndAppearance()
    {
        EntityUid pump = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            user = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            var verbSystem = SEntMan.System<SharedVerbSystem>();
            var verbs = verbSystem.GetLocalVerbs(pump, user, typeof(AlternativeVerb), force: true);

            // Find the direction-toggle verb by looking for its localized text key prefix.
            Verb? directionVerb = null;
            foreach (var v in verbs)
            {
                if (v.Text.Contains("depressurize", System.StringComparison.OrdinalIgnoreCase)
                    || v.Text.Contains("pressurize", System.StringComparison.OrdinalIgnoreCase))
                {
                    directionVerb = v;
                    break;
                }
            }

            Assert.That(directionVerb, Is.Not.Null, "Direction-toggle verb should be present.");
            directionVerb!.Act?.Invoke();

            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(pump);
            Assert.That(comp.Direction, Is.EqualTo(PortableAirPumpDirection.Siphoning),
                "Invoking the direction verb on a fresh pump should switch it to Siphoning mode.");

            // Direction switch must also publish to appearance for the visualizer accent layer.
            var appearance = SEntMan.System<SharedAppearanceSystem>();
            Assert.That(appearance.TryGetData<bool>(pump, PortableAirPumpVisuals.IsReleasing, out var releasing), Is.True);
            Assert.That(releasing, Is.False,
                "Siphoning mode should clear the IsReleasing appearance flag.");
        });
    }

    [Test]
    public async Task PortableAirPumpPowerToggleFlipsEnabled()
    {
        EntityUid pump = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            user = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            var verbSystem = SEntMan.System<SharedVerbSystem>();
            var verbs = verbSystem.GetLocalVerbs(pump, user, typeof(AlternativeVerb), force: true);

            Verb? powerVerb = null;
            foreach (var v in verbs)
            {
                if (v.Text.Contains("turn off", System.StringComparison.OrdinalIgnoreCase)
                    || v.Text.Contains("turn on", System.StringComparison.OrdinalIgnoreCase))
                {
                    powerVerb = v;
                    break;
                }
            }

            Assert.That(powerVerb, Is.Not.Null, "Power-toggle verb should be present.");
            powerVerb!.Act?.Invoke();

            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(pump);
            Assert.That(comp.Enabled, Is.True,
                "Invoking the power verb on a freshly spawned (switched-off) pump should turn it on.");
        });
    }

    [Test]
    public async Task PortableAirPumpHasTankSlotAndActivatableUi()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("PortableAirPump");
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(uid);

            Assert.That(SEntMan.HasComponent<ItemSlotsComponent>(uid), Is.True,
                "Pump should gain an ItemSlots component for the held gas tank.");
            var slotsSys = SEntMan.System<ItemSlotsSystem>();
            Assert.That(slotsSys.TryGetSlot(uid, comp.ContainerName, out _), Is.True,
                "Pump's item slots should include the gas-tank slot under its container key.");

            Assert.That(SEntMan.HasComponent<ActivatableUIComponent>(uid), Is.True,
                "Pump should expose an activatable control UI.");
            Assert.That(SEntMan.HasComponent<UserInterfaceComponent>(uid), Is.True,
                "Pump should carry a UserInterface component bound to the air pump UI key.");
        });
    }

    [Test]
    public async Task PortableAirPumpAcceptsAndHoldsAGasTank()
    {
        EntityUid pump = default;
        EntityUid tank = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            tank = SSpawn("OxygenTank");
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(pump);
            var slots = SEntMan.System<ItemSlotsSystem>();

            Assert.That(slots.TryInsert(pump, comp.ContainerName, tank, null), Is.True,
                "A sealed gas tank should insert into the pump's holding slot.");
            Assert.That(comp.GasTankSlot.Item, Is.EqualTo(tank),
                "The inserted tank should occupy the holding slot.");

            // Inserting a tank must publish the holding overlay flag for the visualizer.
            var appearance = SEntMan.System<SharedAppearanceSystem>();
            Assert.That(appearance.TryGetData<bool>(pump, PortableAirPumpVisuals.IsHolding, out var holding), Is.True);
            Assert.That(holding, Is.True, "Inserting a tank should set the IsHolding appearance flag.");
        });
    }

    [Test]
    public async Task PortableAirPumpBoardIsLatheCraftableAndResearchGated()
    {
        await Server.WaitAssertion(() =>
        {
            // The board prints from an additive _vg lathe recipe...
            // (ids held in locals: the RA0033 analyzer forbids string literals to TryIndex.)
            var boardRecipeId = "PortableAirPumpMachineCircuitBoard";
            var researchId = "AdvancedAtmospherics";

            Assert.That(SProtoMan.TryIndex<LatheRecipePrototype>(boardRecipeId, out var recipe), Is.True,
                "A lathe recipe for the portable air pump board should exist.");
            Assert.That(recipe!.Result?.Id, Is.EqualTo(boardRecipeId),
                "The lathe recipe should produce the portable air pump machine board.");

            // ...and is gated behind the same research node as the portable scrubber board.
            Assert.That(SProtoMan.TryIndex<TechnologyPrototype>(researchId, out var tech), Is.True);
            Assert.That(tech!.RecipeUnlocks.Any(r => r.Id == boardRecipeId), Is.True,
                "AdvancedAtmospherics research should unlock the portable air pump board recipe.");
        });
    }

    [Test]
    public async Task PortableAirPumpIsClickableWithHoverOutline()
    {
        // Clickable + InteractionOutline are client-side components, so spawn on the client
        // and assert against the client entity manager. Regression guard for issue #41: these
        // arrive only through the BaseMachine -> BaseStructure parent chain. Dropping
        // BaseMachinePowered from the parent list without keeping BaseMachine severs that chain
        // (SmallConstructibleMachine and StructureWheeled are both root abstracts), leaving the
        // pump unclickable with no mouse-over highlight.
        EntityUid uid = default;

        await Client.WaitPost(() =>
        {
            uid = CSpawn("PortableAirPump");
        });

        await Client.WaitAssertion(() =>
        {
            Assert.That(CEntMan.HasComponent<ClickableComponent>(uid), Is.True,
                "Pump must carry ClickableComponent (from BaseStructure) or players cannot click it.");
            Assert.That(CEntMan.HasComponent<InteractionOutlineComponent>(uid), Is.True,
                "Pump must carry InteractionOutlineComponent (from BaseMachine) so it highlights on mouse-over.");
        });
    }

    [Test]
    public async Task PortableAirPumpIsPortableAndCellPowered()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("PortableAirPump");
        });

        await Server.WaitAssertion(() =>
        {
            // Atmos ticks must not require anchoring, so the pump can run as a portable unit.
            var atmosDevice = SEntMan.GetComponent<AtmosDeviceComponent>(uid);
            Assert.That(atmosDevice.RequireAnchored, Is.False,
                "Pump must tick while unanchored to work as a portable device.");

            // It runs off an internal power cell rather than station/APC power.
            Assert.That(SEntMan.HasComponent<PowerCellSlotComponent>(uid), Is.True,
                "Pump should carry a PowerCellSlot for its internal power cell.");

            var powerCell = SEntMan.System<PowerCellSystem>();
            Assert.That(powerCell.HasBattery(uid), Is.True,
                "Pump should spawn with a power cell installed.");
            Assert.That(powerCell.HasCharge(uid, 1f), Is.True,
                "The installed cell should start charged so the pump runs out of the box.");
        });
    }

    [Test]
    public async Task PortableAirPumpAutoDisablesWhenReleaseReachesTargetPressure()
    {
        EntityUid pump = default;
        EntityUid tank = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            tank = SSpawn("OxygenTank");
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(pump);
            var slots = SEntMan.System<ItemSlotsSystem>();

            // A held tank is the pump's environment, so the tick needs no grid/atmosphere.
            Assert.That(slots.TryInsert(pump, comp.ContainerName, tank, null), Is.True);

            // A bare OxygenTank spawns empty, so fill it explicitly: pressurize it well past the
            // target so the pressurize goal is already met before the tick runs.
            var tankComp = SEntMan.GetComponent<GasTankComponent>(tank);
            tankComp.Air.AdjustMoles(Gas.Oxygen, 50f); // ≈6094 kPa in a 20 L tank, far above the target

            comp.Enabled = true;
            comp.Direction = PortableAirPumpDirection.Releasing;
            comp.TargetPressure = Atmospherics.OneAtmosphere;

            var ev = new AtmosDeviceUpdateEvent(1f, null, null);
            SEntMan.EventBus.RaiseLocalEvent(pump, ref ev);

            Assert.That(comp.Enabled, Is.False,
                "Reaching the target pressure while pressurizing should switch the pump off.");
        });
    }

    [Test]
    public async Task PortableAirPumpAutoDisablesWhenSiphonReachesTargetPressure()
    {
        EntityUid pump = default;
        EntityUid tank = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            tank = SSpawn("OxygenTank");
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(pump);
            var slots = SEntMan.System<ItemSlotsSystem>();

            Assert.That(slots.TryInsert(pump, comp.ContainerName, tank, null), Is.True);

            // Fill the held tank to ~609 kPa, then set the depressurize target above it so the tank
            // already sits below target and the goal is met before the tick runs.
            var tankComp = SEntMan.GetComponent<GasTankComponent>(tank);
            tankComp.Air.AdjustMoles(Gas.Oxygen, 5f); // ≈609 kPa in a 20 L tank at room temperature

            comp.Enabled = true;
            comp.Direction = PortableAirPumpDirection.Siphoning;
            // Keep the reservoir cap out of the way so this isolates the depressurize target.
            comp.MaxPressure = 1_000_000f;
            comp.TargetPressure = 700f; // above the tank's ~609 kPa: already depressurized enough

            var ev = new AtmosDeviceUpdateEvent(1f, null, null);
            SEntMan.EventBus.RaiseLocalEvent(pump, ref ev);

            Assert.That(comp.Enabled, Is.False,
                "Reaching the target pressure while depressurizing should switch the pump off.");
        });
    }

    [Test]
    public async Task PortableAirPumpAutoDisablesWhenSiphonFillsReservoir()
    {
        EntityUid pump = default;
        EntityUid tank = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            tank = SSpawn("OxygenTank");
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(pump);
            var slots = SEntMan.System<ItemSlotsSystem>();

            Assert.That(slots.TryInsert(pump, comp.ContainerName, tank, null), Is.True);

            comp.Enabled = true;
            comp.Direction = PortableAirPumpDirection.Siphoning;
            // Drop the reservoir cap below the pre-filled reservoir pressure so the pump is "full".
            comp.MaxPressure = 1f;

            var ev = new AtmosDeviceUpdateEvent(1f, null, null);
            SEntMan.EventBus.RaiseLocalEvent(pump, ref ev);

            Assert.That(comp.Enabled, Is.False,
                "Filling the reservoir to its cap while depressurizing should switch the pump off.");
        });
    }

    [Test]
    public async Task PortableAirPumpStaysEnabledWhileActivelyMovingGas()
    {
        EntityUid pump = default;
        EntityUid tank = default;

        await Server.WaitPost(() =>
        {
            pump = SSpawn("PortableAirPump");
            tank = SSpawn("OxygenTank");
        });

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<PortableAirPumpComponent>(pump);
            var slots = SEntMan.System<ItemSlotsSystem>();

            Assert.That(slots.TryInsert(pump, comp.ContainerName, tank, null), Is.True);

            comp.Enabled = true;
            comp.Direction = PortableAirPumpDirection.Releasing;
            // Target far above the tank, so the pump keeps pushing gas and is nowhere near done.
            comp.TargetPressure = 1_000_000f;

            var reservoirBefore = comp.Air.Pressure;

            var ev = new AtmosDeviceUpdateEvent(1f, null, null);
            SEntMan.EventBus.RaiseLocalEvent(pump, ref ev);

            Assert.That(comp.Air.Pressure, Is.LessThan(reservoirBefore),
                "Sanity check: the pump should actually have moved gas out of its reservoir this tick.");
            Assert.That(comp.Enabled, Is.True,
                "A pump that is still making progress toward its target must stay switched on.");
        });
    }
}

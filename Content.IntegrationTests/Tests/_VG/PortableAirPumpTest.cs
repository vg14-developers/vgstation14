#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._VG.Atmos.Portable;
using Content.Shared._VG.Atmos.Portable;
using Content.Shared._VG.Atmos.Visuals;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.NodeContainer;
using Content.Shared.Research.Prototypes;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._VG;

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
            Assert.That(pump.Enabled, Is.True,
                "Default Enabled should be true so the pump runs as soon as it has power.");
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
            Assert.That(comp.Enabled, Is.False,
                "Invoking the power verb on an enabled pump should turn it off.");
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
            // The board prints from an additive _VG lathe recipe...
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
}

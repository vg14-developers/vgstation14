#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._VG.Chemistry;
using Content.Server.Chemistry.Components;
using Content.Server.Power.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Emag.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Integration tests for the VG chem-dispenser energy system (issue #148).
/// </summary>
[TestFixture]
[TestOf(typeof(VGChemDispenserEnergyComponent))]
public sealed class ChemDispenserEnergyTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutions = default!;
    [SidedDependency(Side.Server)] private readonly SolutionTransferSystem _transfer = default!;
    [SidedDependency(Side.Server)] private readonly SharedStorageSystem _storage = default!;

    /// <summary>
    /// A ChemDispenser entity should automatically receive <see cref="VGChemDispenserEnergyComponent"/>
    /// with the correct defaults.
    /// </summary>
    [Test]
    public async Task ChemDispenserSpawnsWithEnergyComponent()
    {
        EntityUid dispenser = default;

        await Server.WaitPost(() =>
        {
            dispenser = SSpawn("ChemDispenser");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<ReagentDispenserComponent>(dispenser),
                "ChemDispenser should have ReagentDispenserComponent.");

            Assert.That(SEntMan.TryGetComponent<VGChemDispenserEnergyComponent>(dispenser, out var energy),
                "ChemDispenser should have VGChemDispenserEnergyComponent after auto-init.");

            Assert.That(energy!.MaxEnergy, Is.EqualTo(50f), "MaxEnergy should default to 50.");
            Assert.That(energy.RechargeRate, Is.EqualTo(2f), "RechargeRate should default to 2.");
            Assert.That(energy.Energy, Is.EqualTo(50f), "Energy should start at MaxEnergy.");
            Assert.That(energy.Emagged, Is.False, "Dispenser should not start emagged.");
        });
    }

    /// <summary>
    /// When the dispenser has zero energy the SolutionTransferAttemptEvent should cancel the dispense.
    /// </summary>
    [Test]
    public async Task ZeroEnergyBlocksDispense()
    {
        EntityUid dispenser = default;
        EntityUid jug = default;
        EntityUid beaker = default;

        await Server.WaitPost(() =>
        {
            dispenser = SSpawn("ChemDispenser");
            // JugAluminium has 240u of Aluminium — it has DrainableSolutionComponent.
            jug = SSpawn("JugAluminium");
            beaker = SSpawn("Beaker");

            // Insert the jug into the dispenser's storage so that
            // Transform.ParentUid of the jug equals the dispenser entity.
            if (SEntMan.TryGetComponent<StorageComponent>(dispenser, out var storage))
                _storage.Insert(dispenser, jug, out _, storageComp: storage);

            // Drain the energy pool to zero.
            var energy = SEntMan.GetComponent<VGChemDispenserEnergyComponent>(dispenser);
            energy.Energy = 0f;
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var energy = SEntMan.GetComponent<VGChemDispenserEnergyComponent>(dispenser);
            Assert.That(energy.Energy, Is.EqualTo(0f), "Energy should still be 0.");

            // Verify parent relationship.
            var jugParent = SEntMan.GetComponent<TransformComponent>(jug).ParentUid;
            Assert.That(jugParent, Is.EqualTo(dispenser),
                "Jug's parent should be the dispenser after storage insertion.");

            // Attempt transfer — expect zero volume increase in the beaker.
            var hasSrc = _solutions.TryGetDrainableSolution(jug, out var src, out _);
            var hasDst = _solutions.TryGetRefillableSolution(beaker, out var dst, out _);
            Assert.That(hasSrc, Is.True, "Jug should have a drainable solution.");
            Assert.That(hasDst, Is.True, "Beaker should have a refillable solution.");

            var volumeBefore = dst!.Value.Comp.Solution.Volume;

            // The energy system's SolutionTransferAttemptEvent handler should cancel this.
            _transfer.Transfer(new SolutionTransferData(
                dispenser, jug, src!.Value, beaker, dst!.Value, FixedPoint2.New(10)));

            var volumeAfter = SEntMan.GetComponent<SolutionComponent>(dst!.Value.Owner).Solution.Volume;

            Assert.That(volumeAfter, Is.EqualTo(volumeBefore),
                "No reagent should have transferred — dispenser had zero energy.");
        });
    }

    /// <summary>
    /// When the dispenser has energy, a transfer succeeds and deducts 1 energy unit.
    /// </summary>
    [Test]
    public async Task HasEnergyAllowsDispenseAndDeducts()
    {
        EntityUid dispenser = default;
        EntityUid jug = default;
        EntityUid beaker = default;

        await Server.WaitPost(() =>
        {
            dispenser = SSpawn("ChemDispenser");
            jug = SSpawn("JugAluminium");
            beaker = SSpawn("Beaker");

            if (SEntMan.TryGetComponent<StorageComponent>(dispenser, out var storage))
                _storage.Insert(dispenser, jug, out _, storageComp: storage);

            // Set energy to exactly 1 (just enough for one dispense).
            var energy = SEntMan.GetComponent<VGChemDispenserEnergyComponent>(dispenser);
            energy.Energy = 1f;
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var hasSrc = _solutions.TryGetDrainableSolution(jug, out var src, out _);
            var hasDst = _solutions.TryGetRefillableSolution(beaker, out var dst, out _);
            Assert.That(hasSrc && hasDst, Is.True, "Jug and beaker should have solutions.");

            var volumeBefore = dst!.Value.Comp.Solution.Volume;

            _transfer.Transfer(new SolutionTransferData(
                dispenser, jug, src!.Value, beaker, dst!.Value, FixedPoint2.New(1)));

            var volumeAfter = SEntMan.GetComponent<SolutionComponent>(dst!.Value.Owner).Solution.Volume;
            Assert.That(volumeAfter, Is.GreaterThan(volumeBefore),
                "Reagent should have transferred when energy > 0.");

            var energy = SEntMan.GetComponent<VGChemDispenserEnergyComponent>(dispenser);
            Assert.That(energy.Energy, Is.EqualTo(0f),
                "Energy should have been deducted by DispenseCost (1) after transfer.");
        });
    }

    /// <summary>
    /// Energy recharges over time when the dispenser is powered.
    /// </summary>
    [Test]
    public async Task EnergyRechargesWhenPowered()
    {
        EntityUid dispenser = default;

        await Server.WaitPost(() =>
        {
            dispenser = SSpawn("ChemDispenser");

            // Drain energy to zero.
            var energy = SEntMan.GetComponent<VGChemDispenserEnergyComponent>(dispenser);
            energy.Energy = 0f;

            // Force powered = true so the recharge can run.
            if (SEntMan.TryGetComponent<ApcPowerReceiverComponent>(dispenser, out var pwr))
            {
                pwr.NeedsPower = false;
                pwr.Powered = true;
            }
        });

        // Run enough ticks to accumulate at least 1 second of simulated time.
        // At 60 TPS, 65 ticks ≈ 1.08 s; recharge rate 2/s → should gain ~2 energy.
        await RunTicksSync(65);

        await Server.WaitAssertion(() =>
        {
            var energy = SEntMan.GetComponent<VGChemDispenserEnergyComponent>(dispenser);
            Assert.That(energy.Energy, Is.GreaterThan(0f),
                "Energy should have recharged above 0 after ~1 second while powered.");
        });
    }

    /// <summary>
    /// Emagging the dispenser sets the Emagged flag and removes the storage whitelist.
    /// </summary>
    [Test]
    public async Task EmagSetsFlag()
    {
        EntityUid dispenser = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            dispenser = SSpawn("ChemDispenser");
            user = SSpawn(null);

            var ev = new GotEmaggedEvent(user, EmagType.Interaction);
            SEntMan.EventBus.RaiseLocalEvent(dispenser, ref ev);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<VGChemDispenserEnergyComponent>(dispenser, out var energy),
                "Dispenser should have energy component.");

            Assert.That(energy!.Emagged, Is.True, "Emagged flag should be true after emag.");

            if (SEntMan.TryGetComponent<StorageComponent>(dispenser, out var storage))
            {
                Assert.That(storage.Whitelist, Is.Null,
                    "Storage whitelist should be null after emag.");
            }
        });
    }

    /// <summary>
    /// A second emag attempt on an already-emagged dispenser should not be handled.
    /// </summary>
    [Test]
    public async Task SecondEmagRejected()
    {
        EntityUid dispenser = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            dispenser = SSpawn("ChemDispenser");
            user = SSpawn(null);

            // First emag.
            var ev1 = new GotEmaggedEvent(user, EmagType.Interaction);
            SEntMan.EventBus.RaiseLocalEvent(dispenser, ref ev1);
        });

        await RunTicksSync(1);

        // Second emag.
        bool secondHandled = false;
        await Server.WaitPost(() =>
        {
            var ev2 = new GotEmaggedEvent(user, EmagType.Interaction);
            SEntMan.EventBus.RaiseLocalEvent(dispenser, ref ev2);
            secondHandled = ev2.Handled;
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(secondHandled, Is.False,
                "Second emag attempt should not be handled (already emagged).");
        });
    }
}

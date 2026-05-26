#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Chemistry.Components;
using Content.Server.Power.Components;
using Content.Shared._VG.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Emag.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Integration tests for the chem-dispenser energy system (issue #148).
/// </summary>
[TestFixture]
[TestOf(typeof(ChemDispenserEnergyComponent))]
public sealed class ChemDispenserEnergyTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutions = default!;
    [SidedDependency(Side.Server)] private readonly SolutionTransferSystem _transfer = default!;
    [SidedDependency(Side.Server)] private readonly SharedStorageSystem _storage = default!;

    /// <summary>
    /// A ChemDispenser entity should automatically receive <see cref="ChemDispenserEnergyComponent"/>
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

            Assert.That(SEntMan.TryGetComponent<ChemDispenserEnergyComponent>(dispenser, out var energy),
                "ChemDispenser should have ChemDispenserEnergyComponent after auto-init.");

            Assert.That(energy!.MaxEnergy, Is.EqualTo(50f), "MaxEnergy should default to 50.");
            Assert.That(energy.RechargeAmount, Is.EqualTo(1f), "RechargeAmount should default to 1.");
            Assert.That(energy.RechargeIntervalSeconds, Is.EqualTo(6f), "RechargeIntervalSeconds should default to 6 (50 × 6s = 5 min full charge).");
            Assert.That(energy.Energy, Is.EqualTo(0f), "Energy should start empty (vg13 parity — must charge up at round start).");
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
            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
            energy.Energy = 0f;
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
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

            // Set energy to exactly 1 (just enough for a 10u dispense — 1 energy
            // = UnitsPerEnergy reagent units, default 10).
            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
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
                dispenser, jug, src!.Value, beaker, dst!.Value, FixedPoint2.New(10)));

            var volumeAfter = SEntMan.GetComponent<SolutionComponent>(dst!.Value.Owner).Solution.Volume;
            Assert.That(volumeAfter, Is.GreaterThan(volumeBefore),
                "Reagent should have transferred when energy > 0.");

            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
            Assert.That(energy.Energy, Is.EqualTo(0f),
                "Energy should have been deducted by 1 (10u / UnitsPerEnergy) after transfer.");
        });
    }

    /// <summary>
    /// Proportional dispense cost: 1 energy = 10u, so 4 energy + a 40u dispense
    /// should drain the pool exactly to zero. Tests the deduction in
    /// <c>OnSolutionTransferred</c>; the upstream-level amount clamp is covered
    /// by manual UI verification.
    /// </summary>
    [Test]
    public async Task ProportionalEnergyDeductionScalesWithAmount()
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

            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
            energy.Energy = 4f;
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var hasSrc = _solutions.TryGetDrainableSolution(jug, out var src, out _);
            var hasDst = _solutions.TryGetRefillableSolution(beaker, out var dst, out _);
            Assert.That(hasSrc && hasDst, Is.True, "Jug and beaker should have solutions.");

            _transfer.Transfer(new SolutionTransferData(
                dispenser, jug, src!.Value, beaker, dst!.Value, FixedPoint2.New(40)));

            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
            Assert.That(energy.Energy, Is.EqualTo(0f),
                "Dispensing 40u with 4 energy should drain the pool exactly to 0 (1 energy = 10u).");
        });
    }

    /// <summary>
    /// After a successful dispense, the source jug must be auto-refilled back to its
    /// max volume — per-chem reserves are infinite, gated only by the energy pool.
    /// </summary>
    [Test]
    public async Task JugAutoRefillsAfterDispense()
    {
        EntityUid dispenser = default;
        EntityUid jug = default;
        EntityUid beaker = default;
        FixedPoint2 jugMaxVolume = default;

        await Server.WaitPost(() =>
        {
            dispenser = SSpawn("ChemDispenser");
            jug = SSpawn("JugAluminium");
            beaker = SSpawn("Beaker");

            if (SEntMan.TryGetComponent<StorageComponent>(dispenser, out var storage))
                _storage.Insert(dispenser, jug, out _, storageComp: storage);

            // Give the dispenser enough energy to perform the dispense.
            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
            energy.Energy = 10f;

            // Snapshot the jug's max volume now that EntityTableContainerFill has
            // filled it.
            if (_solutions.TryGetDrainableSolution(jug, out _, out var jugSol))
                jugMaxVolume = jugSol!.MaxVolume;
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(jugMaxVolume, Is.GreaterThan(FixedPoint2.Zero),
                "Test setup failed — jug should have a non-zero MaxVolume after spawn.");

            var hasSrc = _solutions.TryGetDrainableSolution(jug, out var src, out var jugSolBefore);
            var hasDst = _solutions.TryGetRefillableSolution(beaker, out var dst, out _);
            Assert.That(hasSrc && hasDst, Is.True, "Jug and beaker should have solutions.");
            Assert.That(jugSolBefore!.Volume, Is.EqualTo(jugMaxVolume),
                "Jug should start at its MaxVolume.");

            _transfer.Transfer(new SolutionTransferData(
                dispenser, jug, src!.Value, beaker, dst!.Value, FixedPoint2.New(30)));

            // After the transfer the OnSolutionTransferred handler should have
            // topped the jug back up to MaxVolume.
            var jugSolAfter = SEntMan.GetComponent<SolutionComponent>(src!.Value.Owner).Solution;
            Assert.That(jugSolAfter.Volume, Is.EqualTo(jugMaxVolume),
                "Jug should be refilled to MaxVolume after a dispense (infinite reserves).");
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

            // Dispenser spawns at Energy = 0 by default. Shorten the recharge
            // interval so a single recharge cycle fits comfortably inside the
            // tick budget — production cadence is 34 s, far too long for tests.
            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
            energy.RechargeIntervalSeconds = 0.5f;

            // Force powered = true so the recharge can run.
            if (SEntMan.TryGetComponent<ApcPowerReceiverComponent>(dispenser, out var pwr))
            {
                pwr.NeedsPower = false;
                pwr.Powered = true;
            }
        });

        // At 60 TPS, 65 ticks ≈ 1.08 s; with the test's 0.5 s interval that's
        // enough for at least one recharge cycle (RechargeAmount = 2).
        await RunTicksSync(65);

        await Server.WaitAssertion(() =>
        {
            var energy = SEntMan.GetComponent<ChemDispenserEnergyComponent>(dispenser);
            Assert.That(energy.Energy, Is.GreaterThan(0f),
                "Energy should have recharged above 0 after one recharge cycle while powered.");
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
            Assert.That(SEntMan.TryGetComponent<ChemDispenserEnergyComponent>(dispenser, out var energy),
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

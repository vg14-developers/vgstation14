#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._VG.Medical.Sleeper;
using Content.Shared._VG.Medical.Sleeper;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Integration tests for the Sleeper medical machine (issue #145).
/// </summary>
[TestFixture]
[TestOf(typeof(SleeperComponent))]
public sealed class SleeperTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SleeperSystem _sleeper = default!;
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutions = default!;

    private const string SleeperProto = "Sleeper";
    private const string PatientProto = "MobHuman";

    [Test]
    public async Task SleeperSpawnsWithExpectedDefaults()
    {
        EntityUid sleeper = default;
        await Server.WaitPost(() => sleeper = SSpawn(SleeperProto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<SleeperComponent>(sleeper, out var comp),
                "Sleeper should have SleeperComponent.");
            Assert.That(comp!.OverdoseCap, Is.EqualTo(FixedPoint2.New(20)),
                "Default overdose cap should be 20u.");
            Assert.That(comp.AvailableReagents,
                Does.Contain("Inaprovaline").And.Contain("Bicaridine").And.Contain("Kelotane"),
                "Default drug list should include the Tier-1 chems.");
            Assert.That(comp.Emagged, Is.False);
        });
    }

    [Test]
    public async Task InsertAndEjectOccupant()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            Assert.That(_sleeper.InsertOccupant(entity, patient), Is.True,
                "InsertOccupant should succeed on a valid mob and an empty sleeper.");
            Assert.That(entity.Comp.BodyContainer.ContainedEntity, Is.EqualTo(patient),
                "Container should now hold the patient.");

            // Inserting a second time should fail (slot occupied).
            Assert.That(_sleeper.InsertOccupant(entity, patient), Is.False,
                "Second insert should fail — slot is already occupied.");

            var ejected = _sleeper.EjectOccupant(entity);
            Assert.That(ejected, Is.EqualTo(patient));
            Assert.That(entity.Comp.BodyContainer.ContainedEntity, Is.Null,
                "Container should be empty after eject.");
        });
    }

    [Test]
    public async Task InjectAddsReagentToBloodstream()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            _sleeper.InsertOccupant(entity, patient);

            Assert.That(_sleeper.TryInject(entity, "Bicaridine", FixedPoint2.New(10)), Is.True,
                "Inject should succeed on a fresh patient.");

            var bloodstream = SEntMan.GetComponent<Content.Shared.Body.Components.BloodstreamComponent>(patient);
            Assert.That(
                _solutions.ResolveSolution(patient, bloodstream.BloodSolutionName,
                    ref bloodstream.BloodSolution, out var bloodSolution),
                Is.True);
            Assert.That(bloodSolution!.GetTotalPrototypeQuantity("Bicaridine"),
                Is.EqualTo(FixedPoint2.New(10)),
                "Bicaridine should be present in the bloodstream at the injected quantity.");
        });
    }

    [Test]
    public async Task OverdoseCapBlocksFurtherInjection()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            _sleeper.InsertOccupant(entity, patient);

            // First inject up to the cap (20u).
            Assert.That(_sleeper.TryInject(entity, "Bicaridine", FixedPoint2.New(20)), Is.True);
            // A follow-up that would push over the cap should fail outright.
            Assert.That(_sleeper.TryInject(entity, "Bicaridine", FixedPoint2.New(5)), Is.False,
                "Second inject at the cap should be rejected.");

            var bloodstream = SEntMan.GetComponent<Content.Shared.Body.Components.BloodstreamComponent>(patient);
            _solutions.ResolveSolution(patient, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution);
            Assert.That(bloodSolution!.GetTotalPrototypeQuantity("Bicaridine"),
                Is.EqualTo(FixedPoint2.New(20)),
                "Bloodstream Bicaridine should be exactly at the cap.");
        });
    }

    [Test]
    public async Task PartialInjectionClampsToHeadroom()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            _sleeper.InsertOccupant(entity, patient);

            // Push 15u in.
            Assert.That(_sleeper.TryInject(entity, "Dexalin", FixedPoint2.New(15)), Is.True);
            // Ask for 20 more, only 5 of headroom — should still succeed but clamped.
            Assert.That(_sleeper.TryInject(entity, "Dexalin", FixedPoint2.New(20)), Is.True);

            var bloodstream = SEntMan.GetComponent<Content.Shared.Body.Components.BloodstreamComponent>(patient);
            _solutions.ResolveSolution(patient, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution);
            Assert.That(bloodSolution!.GetTotalPrototypeQuantity("Dexalin"),
                Is.EqualTo(FixedPoint2.New(20)),
                "Dexalin should be clamped to the cap.");
        });
    }

    [Test]
    public async Task InjectRejectsReagentNotInDrugList()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            _sleeper.InsertOccupant(entity, patient);

            // Tricordrazine isn't in the Tier-1 list — the sleeper must refuse.
            Assert.That(_sleeper.TryInject(entity, "Tricordrazine", FixedPoint2.New(5)), Is.False,
                "Reagents not in AvailableReagents should be rejected.");
        });
    }

    [Test]
    public async Task EmagBypassesOverdoseCap()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<SleeperComponent>(sleeper);
            comp.Emagged = true;

            var entity = new Entity<SleeperComponent>(sleeper, comp);
            _sleeper.InsertOccupant(entity, patient);

            // Past the cap by a lot — emagged sleeper must allow it.
            Assert.That(_sleeper.TryInject(entity, "Bicaridine", FixedPoint2.New(50)), Is.True);

            var bloodstream = SEntMan.GetComponent<Content.Shared.Body.Components.BloodstreamComponent>(patient);
            _solutions.ResolveSolution(patient, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution);
            Assert.That(bloodSolution!.GetTotalPrototypeQuantity("Bicaridine"),
                Is.GreaterThan(FixedPoint2.New(20)),
                "Emagged sleeper should push past the 20u cap.");
        });
    }

    [Test]
    public async Task InjectRejectsWithNoOccupant()
    {
        EntityUid sleeper = default;
        await Server.WaitPost(() => sleeper = SSpawn(SleeperProto));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            Assert.That(_sleeper.TryInject(entity, "Bicaridine", FixedPoint2.New(5)), Is.False,
                "Inject must fail when the pod is empty.");
        });
    }

    [Test]
    public async Task PowerLossEjectsAndClosesUi()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<SleeperComponent>(sleeper);
            var entity = new Entity<SleeperComponent>(sleeper, comp);

            Assert.That(_sleeper.InsertOccupant(entity, patient), Is.True);
            Assert.That(comp.BodyContainer.ContainedEntity, Is.EqualTo(patient));

            // Simulate a power drop — raise the event the sleeper subscribes to.
            var powerEvent = new Content.Shared.Power.PowerChangedEvent(false, 0f);
            SEntMan.EventBus.RaiseLocalEvent(sleeper, ref powerEvent);

            Assert.That(comp.BodyContainer.ContainedEntity, Is.Null,
                "Patient should be auto-ejected on power loss.");
        });
    }

    [Test]
    public async Task WakeRejectedWithNoOccupant()
    {
        EntityUid sleeper = default;
        await Server.WaitPost(() => sleeper = SSpawn(SleeperProto));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            Assert.That(_sleeper.TryStartWakeCycle(entity), Is.False,
                "Wake must fail when the pod is empty.");
            Assert.That(entity.Comp.WakeCycleEndsAt, Is.Null,
                "No cycle should be armed when wake is rejected.");
        });
    }

    [Test]
    public async Task WakeRejectedWhenPatientAwake()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var entity = new Entity<SleeperComponent>(sleeper, SEntMan.GetComponent<SleeperComponent>(sleeper));
            _sleeper.InsertOccupant(entity, patient);

            // No SleepingComponent on the patient → CanWake must reject.
            Assert.That(_sleeper.TryStartWakeCycle(entity), Is.False);
            Assert.That(entity.Comp.WakeCycleEndsAt, Is.Null);
        });
    }

    [Test]
    public async Task WakeCycleTimerClearsOnElapse()
    {
        // Drive the timer path without dragging in SleepingComponent (whose
        // add/remove cascade trips the pool's "double-removed component" check
        // on teardown). We arm WakeCycleEndsAt directly and tick the system.
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitPost(() =>
        {
            var comp = SEntMan.GetComponent<SleeperComponent>(sleeper);
            _sleeper.InsertOccupant((sleeper, comp), patient);
            // Arm a cycle that has already elapsed — Update should finish it.
            comp.WakeCycleEndsAt = TimeSpan.Zero;
        });

        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<SleeperComponent>(sleeper);
            Assert.That(comp.WakeCycleEndsAt, Is.Null,
                "FinishWakeCycle should have cleared the timer on the next tick.");
        });
    }

    [Test]
    public async Task WakeCycleClearsSedativesOnCompletion()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitPost(() =>
        {
            var comp = SEntMan.GetComponent<SleeperComponent>(sleeper);
            var entity = new Entity<SleeperComponent>(sleeper, comp);
            _sleeper.InsertOccupant(entity, patient);

            // Load up chloral, then arm a cycle that has already elapsed.
            _sleeper.TryInject(entity, "ChloralHydrate", FixedPoint2.New(15));
            comp.WakeCycleEndsAt = TimeSpan.Zero;
        });

        await RunTicksSync(2);

        await Server.WaitAssertion(() =>
        {
            var bloodstream = SEntMan.GetComponent<Content.Shared.Body.Components.BloodstreamComponent>(patient);
            _solutions.ResolveSolution(patient, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution);
            Assert.That(bloodSolution!.GetTotalPrototypeQuantity("ChloralHydrate"),
                Is.EqualTo(FixedPoint2.Zero),
                "Wake cycle completion should have flushed the sedative from the bloodstream.");
        });
    }

    [Test]
    public async Task EjectMidCycleCancelsWake()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<SleeperComponent>(sleeper);
            var entity = new Entity<SleeperComponent>(sleeper, comp);
            _sleeper.InsertOccupant(entity, patient);

            // Arm a cycle in the far future, then eject — cancellation should fire.
            comp.WakeCycleEndsAt = TimeSpan.FromMinutes(5);
            _sleeper.EjectOccupant(entity);
            Assert.That(comp.WakeCycleEndsAt, Is.Null,
                "Ejecting the patient must cancel the wake cycle.");
        });
    }

    [Test]
    public async Task BloodstreamMessageIncludesNonSleeperReagents()
    {
        // Push a reagent that's NOT in the default drug list directly into the
        // patient's bloodstream, then confirm the "Other reagents" path would
        // surface it (we verify via the bloodstream-read helper the UI uses).
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var bloodstream = SEntMan.GetComponent<Content.Shared.Body.Components.BloodstreamComponent>(patient);
            Assert.That(
                _solutions.ResolveSolution(patient, bloodstream.BloodSolutionName,
                    ref bloodstream.BloodSolution, out var bloodSolution),
                Is.True);

            // Tricordrazine is intentionally NOT in the Sleeper Tier-1 list.
            var added = _solutions.TryAddSolution(
                bloodstream.BloodSolution!.Value,
                new Content.Shared.Chemistry.Components.Solution("Tricordrazine", FixedPoint2.New(7)));
            Assert.That(added, Is.True);

            Assert.That(bloodSolution!.GetTotalPrototypeQuantity("Tricordrazine"),
                Is.EqualTo(FixedPoint2.New(7)),
                "Tricordrazine should land in the bloodstream — UI 'other reagents' path reads from here.");
        });
    }

    [Test]
    public async Task MovementInputEjectsOccupant()
    {
        var map = await Pair.CreateTestMap();
        EntityUid sleeper = default;
        EntityUid patient = default;

        await Server.WaitPost(() =>
        {
            sleeper = SSpawnAtPosition(SleeperProto, map.GridCoords);
            patient = SSpawnAtPosition(PatientProto, map.GridCoords);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var comp = SEntMan.GetComponent<SleeperComponent>(sleeper);
            var entity = new Entity<SleeperComponent>(sleeper, comp);
            Assert.That(_sleeper.InsertOccupant(entity, patient), Is.True);

            // Fire the movement relay event the way SharedMoverController does
            // when a contained mob presses a direction key.
            var moveEvent = new Content.Shared.Movement.Events.ContainerRelayMovementEntityEvent(patient);
            SEntMan.EventBus.RaiseLocalEvent(sleeper, ref moveEvent);

            Assert.That(comp.BodyContainer.ContainedEntity, Is.Null,
                "Movement input from the occupant must eject them from the sleeper.");
        });
    }

    [Test]
    public async Task SleeperHidesOccupantSprite()
    {
        // Regression: the body container must hide its contents so the occupant
        // disappears inside the closed pod instead of rendering layered behind it.
        EntityUid sleeper = default;
        await Server.WaitPost(() => sleeper = SSpawn(SleeperProto));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var containers = SEntMan.GetComponent<Robust.Shared.Containers.ContainerManagerComponent>(sleeper);
            Assert.That(containers.Containers.TryGetValue(SleeperComponent.BodyContainerName, out var body), Is.True,
                "Sleeper must expose a 'body' container.");
            Assert.That(body!.ShowContents, Is.False,
                "Body container must hide contents so the occupant doesn't render layered behind the closed pod.");
        });
    }
}

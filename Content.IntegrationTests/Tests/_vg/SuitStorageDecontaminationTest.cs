#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Storage;
using Content.Server.Forensics;
using Content.Shared._vg.Storage;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the suit storage unit's UV decontamination cycle.
/// Faithful port of vg13 <c>/obj/machinery/suit_storage_unit/proc/start_UV</c>
/// (<c>code/game/machinery/suit_storage_unit.dm:480</c>).
/// </summary>
[TestFixture]
[TestOf(typeof(SuitStorageDecontaminationComponent))]
public sealed class SuitStorageDecontaminationTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SuitStorageDecontaminationSystem _decon = default!;
    [SidedDependency(Side.Server)] private readonly SharedEntityStorageSystem _entityStorage = default!;

    private const string UnitProto = "SuitStorageEVA";

    /// <summary>The EVA suit storage unit carries the decontamination component (reachable on the map fill).</summary>
    [Test]
    public async Task SuitStorageUnitHasDecontaminationComponent()
    {
        EntityUid unit = default;
        await Server.WaitPost(() => unit = SSpawn(UnitProto));

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<SuitStorageDecontaminationComponent>(unit, out var comp), Is.True,
                "Suit storage unit should have the decontamination component.");
            // vg13 cycle is 4 ticks of 5 s = 20 s. suit_storage_unit.dm:498-510.
            Assert.That(comp!.CycleDuration, Is.EqualTo(TimeSpan.FromSeconds(20)),
                "Cycle duration should be the vg13 20 s.");
            Assert.That(comp.SuperUv, Is.False, "Default intensity should be low (185nm).");
            Assert.That(comp.CycleEndsAt, Is.Null, "A freshly spawned unit should not be mid-cycle.");
        });
    }

    /// <summary>A closed, filled unit runs the low-UV cycle and wipes forensics off the stored gear.</summary>
    [Test]
    public async Task LowUvCycleClearsForensics()
    {
        var map = await Pair.CreateTestMap();
        EntityUid unit = default;

        await Server.WaitPost(() => unit = SSpawnAtPosition(UnitProto, map.GridCoords));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var storage = SEntMan.GetComponent<EntityStorageComponent>(unit);
            // Map-spawn fill leaves the unit closed and stocked.
            Assert.That(storage.Open, Is.False, "EVA unit should spawn closed.");
            Assert.That(storage.Contents.ContainedEntities, Is.Not.Empty, "EVA unit should spawn stocked.");

            // Dirty one stored item so we can prove the cycle wipes it.
            var dirty = storage.Contents.ContainedEntities[0];
            var forensics = SEntMan.EnsureComponent<ForensicsComponent>(dirty);
            forensics.DNAs.Add("ACGTACGTACGTACGT");
            forensics.Fingerprints.Add("DEADBEEF");

            var ent = new Entity<SuitStorageDecontaminationComponent>(
                unit, SEntMan.GetComponent<SuitStorageDecontaminationComponent>(unit));
            Assert.That(_decon.TryStartCycle(ent), Is.True, "Cycle should arm on a closed, filled unit.");
            Assert.That(ent.Comp.CycleEndsAt, Is.Not.Null, "Cycle should be running after a successful start.");
        });

        // vg13 cycle is 20 s; run a hair past it.
        await RunSeconds(21f);

        await Server.WaitAssertion(() =>
        {
            var storage = SEntMan.GetComponent<EntityStorageComponent>(unit);
            var item = storage.Contents.ContainedEntities[0];

            Assert.That(SEntMan.TryGetComponent<ForensicsComponent>(item, out var forensics), Is.True);
            Assert.That(forensics!.DNAs, Is.Empty, "Low-UV cycle should wipe DNA off stored gear.");
            Assert.That(forensics.Fingerprints, Is.Empty, "Low-UV cycle should wipe fingerprints off stored gear.");

            var comp = SEntMan.GetComponent<SuitStorageDecontaminationComponent>(unit);
            Assert.That(comp.CycleEndsAt, Is.Null, "Cycle should have ended.");
        });
    }

    /// <summary>An empty unit refuses to cycle. vg13 start_UV aborts on empty bays (suit_storage_unit.dm:486).</summary>
    [Test]
    public async Task EmptyUnitRefusesCycle()
    {
        var map = await Pair.CreateTestMap();
        EntityUid unit = default;

        // Bare base unit (no fill) so the bays start empty.
        await Server.WaitPost(() => unit = SSpawnAtPosition("SuitStorageBase", map.GridCoords));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var ent = new Entity<SuitStorageDecontaminationComponent>(
                unit, SEntMan.GetComponent<SuitStorageDecontaminationComponent>(unit));
            Assert.That(_decon.TryStartCycle(ent), Is.False, "An empty unit should refuse to cycle.");
            Assert.That(ent.Comp.CycleEndsAt, Is.Null);
        });
    }

    /// <summary>An open unit refuses to cycle. vg13 start_UV aborts while open (suit_storage_unit.dm:481).</summary>
    [Test]
    public async Task OpenUnitRefusesCycle()
    {
        var map = await Pair.CreateTestMap();
        EntityUid unit = default;

        await Server.WaitPost(() => unit = SSpawnAtPosition(UnitProto, map.GridCoords));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            _entityStorage.OpenStorage(unit);
            var ent = new Entity<SuitStorageDecontaminationComponent>(
                unit, SEntMan.GetComponent<SuitStorageDecontaminationComponent>(unit));
            Assert.That(_decon.TryStartCycle(ent), Is.False, "An open unit should refuse to cycle.");
        });
    }

    /// <summary>The super-UV intensity incinerates the contents. vg13 start_UV super-cycle (suit_storage_unit.dm:537).</summary>
    [Test]
    public async Task SuperUvCycleDestroysContents()
    {
        var map = await Pair.CreateTestMap();
        EntityUid unit = default;
        EntityUid victimItem = default;

        await Server.WaitPost(() => unit = SSpawnAtPosition(UnitProto, map.GridCoords));
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var storage = SEntMan.GetComponent<EntityStorageComponent>(unit);
            victimItem = storage.Contents.ContainedEntities[0];

            var comp = SEntMan.GetComponent<SuitStorageDecontaminationComponent>(unit);
            comp.SuperUv = true;

            var ent = new Entity<SuitStorageDecontaminationComponent>(unit, comp);
            Assert.That(_decon.TryStartCycle(ent), Is.True, "Super-UV cycle should arm on a closed, filled unit.");
        });

        await RunSeconds(21f);

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(victimItem), Is.False,
                "Super-UV cycle should incinerate the stored gear.");
            var storage = SEntMan.GetComponent<EntityStorageComponent>(unit);
            Assert.That(storage.Open, Is.True, "Super-UV cycle should grind the unit open at the end.");
        });
    }
}

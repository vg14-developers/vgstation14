#nullable enable annotations
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._vg.Teleportation;
using Content.Shared._vg.Teleportation.Components;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Parity coverage for the teleporter hub pad + tracking beacon (vg13
/// /obj/machinery/teleport/hub, code/game/machinery/teleporter.dm:239, and /obj/item/beacon,
/// code/game/objects/items/beacon.dm:3): an engaged pad teleports an entity that steps onto it
/// to the nearest same-frequency tracking beacon; a disengaged pad does nothing; a frequency
/// mismatch is no destination; and a beacon on the pad's own tile is rejected.
/// </summary>
[TestFixture]
[TestOf(typeof(TeleporterHubComponent))]
[TestOf(typeof(TrackingBeaconComponent))]
public sealed class TeleporterHubTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: TeleporterHubDummy
  components:
  - type: Transform
    anchored: true
  - type: TeleporterHub
    frequency: 1459
  - type: Appearance

- type: entity
  id: TrackingBeaconDummy
  components:
  - type: Transform
  - type: TrackingBeacon
    frequency: 1459

- type: entity
  id: TrackingBeaconOffFrequencyDummy
  components:
  - type: Transform
  - type: TrackingBeacon
    frequency: 1460

- type: entity
  id: TeleportSubjectDummy
  components:
  - type: Transform
";

    /// <summary>
    /// An engaged pad teleports an entity that steps onto it to a same-frequency beacon placed
    /// elsewhere on the grid. Mirrors vg13 hub Crossed() → teleport (teleporter.dm:307).
    /// </summary>
    [Test]
    public async Task EngagedPadTeleportsStepperToBeacon()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var hubSys = em.System<TeleporterHubSystem>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var hub = em.SpawnEntity("TeleporterHubDummy", testMap.GridCoords);
            var beacon = em.SpawnEntity("TrackingBeaconDummy", testMap.GridCoords);
            var subject = em.SpawnEntity("TeleportSubjectDummy", testMap.GridCoords);

            // Beacon five tiles east; subject starts on the pad.
            var basePos = xs.GetWorldPosition(hub);
            xs.SetWorldPosition(beacon, basePos + new Vector2(5, 0));
            xs.SetWorldPosition(subject, basePos);

            var hubComp = em.GetComponent<TeleporterHubComponent>(hub);
            hubSys.SetEngaged((hub, hubComp), true);

            var ev = new StepTriggeredOnEvent(hub, subject);
            em.EventBus.RaiseLocalEvent(hub, ref ev);

            var subjectPos = xs.GetWorldPosition(subject);
            var beaconPos = xs.GetWorldPosition(beacon);
            Assert.That((subjectPos - beaconPos).Length(), Is.LessThan(0.5f),
                "an engaged pad should teleport the stepper onto the same-frequency beacon");
        });
    }

    /// <summary>
    /// A disengaged pad never teleports — vg13's Crossed() short-circuits on
    /// <c>engaged</c> (teleporter.dm:308).
    /// </summary>
    [Test]
    public async Task DisengagedPadDoesNotTeleport()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var hub = em.SpawnEntity("TeleporterHubDummy", testMap.GridCoords);
            var beacon = em.SpawnEntity("TrackingBeaconDummy", testMap.GridCoords);
            var subject = em.SpawnEntity("TeleportSubjectDummy", testMap.GridCoords);

            var basePos = xs.GetWorldPosition(hub);
            xs.SetWorldPosition(beacon, basePos + new Vector2(5, 0));
            xs.SetWorldPosition(subject, basePos);

            // hub starts disengaged (default).
            var ev = new StepTriggeredOnEvent(hub, subject);
            em.EventBus.RaiseLocalEvent(hub, ref ev);

            Assert.That((xs.GetWorldPosition(subject) - basePos).Length(), Is.LessThan(0.5f),
                "a disengaged pad must leave the stepper where it is");
        });
    }

    /// <summary>
    /// A beacon on a different frequency is not a valid destination — vg13 only offers beacons
    /// whose frequency matches the teleporter's (teleporter.dm:163).
    /// </summary>
    [Test]
    public async Task FrequencyMismatchIsNoDestination()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var hubSys = em.System<TeleporterHubSystem>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var hub = em.SpawnEntity("TeleporterHubDummy", testMap.GridCoords);
            // The only beacon present is tuned off the pad's frequency.
            var beacon = em.SpawnEntity("TrackingBeaconOffFrequencyDummy", testMap.GridCoords);

            var basePos = xs.GetWorldPosition(hub);
            xs.SetWorldPosition(beacon, basePos + new Vector2(5, 0));

            var hubComp = em.GetComponent<TeleporterHubComponent>(hub);
            Assert.That(hubSys.FindNearestBeacon((hub, hubComp)), Is.Null,
                "a beacon on a different frequency must not be selected as a destination");
        });
    }

    /// <summary>
    /// Of two same-frequency beacons, the pad locks onto the nearer one — vg13's destination
    /// list is distance-agnostic per entry, but the hub teleports to a single locked target;
    /// nearest is the deterministic choice for the auto-locked pad.
    /// </summary>
    [Test]
    public async Task PadLocksOntoNearestBeacon()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var hubSys = em.System<TeleporterHubSystem>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var hub = em.SpawnEntity("TeleporterHubDummy", testMap.GridCoords);
            var near = em.SpawnEntity("TrackingBeaconDummy", testMap.GridCoords);
            var far = em.SpawnEntity("TrackingBeaconDummy", testMap.GridCoords);

            var basePos = xs.GetWorldPosition(hub);
            xs.SetWorldPosition(near, basePos + new Vector2(2, 0));
            xs.SetWorldPosition(far, basePos + new Vector2(8, 0));

            var hubComp = em.GetComponent<TeleporterHubComponent>(hub);
            Assert.That(hubSys.FindNearestBeacon((hub, hubComp)), Is.EqualTo(near),
                "the pad should lock onto the closest same-frequency beacon");
        });
    }

    /// <summary>
    /// A beacon co-located with the pad is rejected ("you didn't move at all", teleporter.dm:320):
    /// the stepper is not teleported into itself.
    /// </summary>
    [Test]
    public async Task BeaconOnPadTileDoesNotTeleport()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var hubSys = em.System<TeleporterHubSystem>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var hub = em.SpawnEntity("TeleporterHubDummy", testMap.GridCoords);
            var beacon = em.SpawnEntity("TrackingBeaconDummy", testMap.GridCoords);
            var subject = em.SpawnEntity("TeleportSubjectDummy", testMap.GridCoords);

            var basePos = xs.GetWorldPosition(hub);
            // Beacon and subject both sit on the pad's own tile.
            xs.SetWorldPosition(beacon, basePos);
            xs.SetWorldPosition(subject, basePos);

            hubSys.SetEngaged((hub, em.GetComponent<TeleporterHubComponent>(hub)), true);

            var ev = new StepTriggeredOnEvent(hub, subject);
            em.EventBus.RaiseLocalEvent(hub, ref ev);

            Assert.That((xs.GetWorldPosition(subject) - basePos).Length(), Is.LessThan(0.5f),
                "a destination on the pad's own tile must not move the stepper");
        });
    }
}

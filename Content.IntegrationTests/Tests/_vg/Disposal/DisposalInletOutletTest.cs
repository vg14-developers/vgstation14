#nullable enable annotations
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._vg.Disposal;
using Content.Server.Disposal.Holder;
using Content.Shared._vg.Disposal;
using Content.Shared.Disposal.Tube;
using Content.Shared.Disposal.Unit;
using Content.Shared.Physics;
using Content.Shared.Rotatable;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Maths;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.UnitTesting.Pool;

namespace Content.IntegrationTests.Tests._vg.Disposal;

[TestFixture]
[TestOf(typeof(DisposalInletComponent))]
[TestOf(typeof(DisposalOutletComponent))]
public sealed class DisposalInletOutletTest : GameTest
{
    // The inlet/outlet dummies mirror the real prototypes: surface machines that sit ON a
    // separate DisposalTrunk (the pipe entry) and do NOT carry DisposalEntry/DisposalTube
    // themselves. Tests that exercise the network co-locate a real DisposalTrunk under them.
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: DisposalInletDummy
  components:
  - type: Appearance
  - type: DisposalInlet
    tags:
    - testtag
  - type: Rotatable
  - type: Transform
    anchored: true

- type: entity
  id: DisposalOutletDummy
  components:
  - type: Appearance
  - type: DisposalOutlet
  - type: Rotatable
  - type: Transform
    anchored: true

- type: entity
  id: DisposalItemDummy
  components:
  - type: Item
  - type: Physics
    bodyType: Dynamic
  - type: Fixtures
    fixtures:
      fix1:
        shape:
          !type:PhysShapeCircle
          radius: 0.35
        density: 50

- type: entity
  id: DisposalInertDummy # neither Item nor MobState — must be rejected
  components:
  - type: Transform
";

    /// <summary>
    /// Lays a horizontal row of <paramref name="width"/> tiles on the test map so multiple
    /// disposal pieces can each anchor to a real tile.
    /// </summary>
    private static void LayTiles(IEntityManager em, TestMapData testMap, int width)
    {
        var mapSys = em.System<SharedMapSystem>();
        for (var i = 0; i < width; i++)
            mapSys.SetTile(testMap.Grid.Owner, testMap.Grid.Comp, testMap.GridCoords.Offset(new Vector2(i, 0)), testMap.Tile.Tile);
    }

    /// <summary>
    /// (Re)places <paramref name="ent"/> at <paramref name="tileOffset"/> from
    /// <paramref name="basePos"/> facing <paramref name="deg"/>, anchored.
    /// </summary>
    private static void Place(IEntityManager em, SharedTransformSystem xs, EntityUid ent, Vector2 basePos, Vector2 tileOffset, double deg)
    {
        var xform = em.GetComponent<TransformComponent>(ent);
        xs.Unanchor(ent, xform);
        xs.SetWorldPosition(ent, basePos + tileOffset);
        xs.SetLocalRotation(ent, Angle.FromDegrees(deg));
        xs.AnchorEntity((ent, xform));
    }

    /// <summary>
    /// The inlet and outlet are surface machines that sit on a trunk — they must NOT be pipe
    /// entries themselves (no <see cref="DisposalEntryComponent"/>/<c>DisposalTube</c>), and
    /// they must be <see cref="RotatableComponent"/> so a player can aim the intake mouth /
    /// eject direction with the right-click Rotate verb (vg13's independently-rotatable
    /// chute/outlet dir). Rotation is gated to the UNANCHORED state — <c>RotateWhileAnchored</c>
    /// is false, so a bolted-down machine can't be spun (RotatableSystem hides the verb on an
    /// anchored Static body); unbolt to re-aim, then bolt back down.
    /// </summary>
    [Test]
    public async Task InletAndOutletAreRotatableSurfaceMachines()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            void AssertSurfaceMachine(string proto)
            {
                var ent = em.SpawnEntity(proto, testMap.GridCoords);
                Assert.Multiple(() =>
                {
                    Assert.That(em.HasComponent<RotatableComponent>(ent), Is.True,
                        $"{proto} must be Rotatable so its facing can be aimed in-game");
                    Assert.That(em.GetComponent<RotatableComponent>(ent).RotateWhileAnchored, Is.False,
                        $"{proto} must only rotate while UNANCHORED — the Rotate verb is hidden once it is bolted down");
                    Assert.That(em.HasComponent<DisposalEntryComponent>(ent), Is.False,
                        $"{proto} must NOT be a pipe entry itself — it sits on a separate trunk");
                    Assert.That(em.HasComponent<Content.Shared.Disposal.Tube.DisposalTubeComponent>(ent), Is.False,
                        $"{proto} must NOT be a disposal tube itself — the trunk beneath does the plumbing");
                });
            }

            AssertSurfaceMachine("DisposalInlet");
            AssertSurfaceMachine("DisposalOutlet");
        });
    }

    /// <summary>
    /// On flush the inlet hands its batch to the trunk it sits on: a holder is spawned in the
    /// co-located trunk and routed into the pipes in the TRUNK's direction (not the inlet's —
    /// the inlet's facing is only the intake mouth). Mirrors vg13's chute flushing into the
    /// disposalpipe/trunk beneath it. The inlet's own "testtag" is stamped onto the holder so
    /// downstream routers can match it.
    /// </summary>
    [Test]
    public async Task InletFlushesIntoColocatedTrunkInTrunkDirection()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            LayTiles(em, testMap, 2);

            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var trunk = em.SpawnEntity("DisposalTrunk", testMap.GridCoords);
            var basePos = xs.GetWorldPosition(inlet);

            // Inlet and trunk share the (0,0) tile (machine on trunk). The trunk faces East
            // (into the pipe run); the inlet faces South — a different direction on purpose,
            // to prove routing follows the TRUNK, not the inlet's mouth.
            Place(em, xs, trunk, basePos, new Vector2(0, 0), 90);  // trunk → East
            Place(em, xs, inlet, basePos, new Vector2(0, 0), 0);   // inlet mouth → South

            var item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var comp = em.GetComponent<DisposalInletComponent>(inlet);

            inletSys.TryHold((inlet, comp), item, bypassDirection: true);
            Assert.That(inletSys.CompleteFlush((inlet, comp)), Is.True);

            // The flushed item now rides a holder that entered the network at the co-located
            // TRUNK (the real pipe entry), not the inlet — find it via the item's holder link.
            Assert.That(em.TryGetComponent<BeingDisposedComponent>(item, out var beingDisposed), Is.True,
                "flushed item must be attached to a disposal holder");

            var holder = em.GetComponent<DisposalHolderComponent>(beingDisposed.Holder);
            Assert.Multiple(() =>
            {
                Assert.That(holder.Container.ContainedEntities, Contains.Item(item),
                    "the held item should ride the holder");
                Assert.That(holder.CurrentDirection, Is.EqualTo(Direction.East),
                    "routing follows the trunk's direction (East), not the inlet's mouth (South)");
                Assert.That(holder.Tags, Contains.Item("testtag"),
                    "the inlet's routing tag must be stamped onto the holder");
            });
        });
    }

    /// <summary>
    /// An inlet with no trunk beneath it has nowhere to send a flush, so it must not silently
    /// eat the held entities — <see cref="DisposalInletSystem.CompleteFlush"/> reports failure
    /// and releases the buffer (vg13's chute does nothing without its trunk).
    /// </summary>
    [Test]
    public async Task InletWithoutTrunkReleasesContents()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var containerSys = em.System<SharedContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var comp = em.GetComponent<DisposalInletComponent>(inlet);

            Assert.That(inletSys.TryHold((inlet, comp), item, bypassDirection: true), Is.True);
            Assert.That(inletSys.CompleteFlush((inlet, comp)), Is.False,
                "no trunk under the inlet → flush cannot commit");

            // The item is released back out (not destroyed, not still buffered).
            Assert.That(em.EntityExists(item), Is.True, "the held item must not be destroyed");
            if (containerSys.TryGetContainer(inlet, DisposalInletSystem.HeldContainerId, out var held))
                Assert.That(held.ContainedEntities, Does.Not.Contain(item),
                    "the held buffer must be emptied when there is no trunk to flush into");
        });
    }

    /// <summary>
    /// End-to-end: inlet+trunk → straight pipe → outlet+trunk carries a held item through the
    /// network and the outlet catches it (it is NOT ejected back at the inlet). The catch is
    /// the proof of correct routing AND of the animate-then-expel ordering: the item is parked
    /// in the outlet's buffer with an eject pending, not thrown on arrival. We then drive the
    /// expel directly (the timer is 2s of real animation) and check it is thrown out the
    /// outlet's own facing direction.
    /// </summary>
    [Test]
    public async Task InletRoutesThroughPipesToOutletWhichCatchesThenExpels()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var outletSys = em.System<DisposalOutletSystem>();
        var containerSys = em.System<SharedContainerSystem>();
        var xs = em.System<SharedTransformSystem>();

        EntityUid inlet = default, outlet = default, item = default;

        await server.WaitAssertion(() =>
        {
            LayTiles(em, testMap, 3);

            inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var inletTrunk = em.SpawnEntity("DisposalTrunk", testMap.GridCoords);
            var pipe = em.SpawnEntity("DisposalPipe", testMap.GridCoords);
            outlet = em.SpawnEntity("DisposalOutletDummy", testMap.GridCoords);
            var outletTrunk = em.SpawnEntity("DisposalTrunk", testMap.GridCoords);

            var basePos = xs.GetWorldPosition(inlet);

            // inlet+trunk at (0,0) feeding East; straight pipe at (1,0); outlet+trunk at (2,0).
            // The outlet's trunk faces West (back into the pipe) while the outlet itself faces
            // East — it ejects out its front, away from the pipe, exactly opposite its trunk.
            Place(em, xs, inletTrunk, basePos, new Vector2(0, 0), 90);   // trunk → East (into pipe)
            Place(em, xs, inlet, basePos, new Vector2(0, 0), 0);         // inlet mouth (unused here)
            Place(em, xs, pipe, basePos, new Vector2(1, 0), 90);         // straight E-W
            Place(em, xs, outletTrunk, basePos, new Vector2(2, 0), 270); // trunk → West (into pipe)
            Place(em, xs, outlet, basePos, new Vector2(2, 0), 90);       // outlet ejects East

            item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var comp = em.GetComponent<DisposalInletComponent>(inlet);
            inletSys.TryHold((inlet, comp), item, bypassDirection: true);
            Assert.That(inletSys.CompleteFlush((inlet, comp)), Is.True);

            // Freshly flushed holder heads East into the pipe (the trunk's direction).
            Assert.That(em.TryGetComponent<BeingDisposedComponent>(item, out var beingDisposed), Is.True,
                "flushed item must be attached to a disposal holder");
            var holder = em.GetComponent<DisposalHolderComponent>(beingDisposed.Holder);
            Assert.That(holder.CurrentDirection, Is.EqualTo(Direction.East));
        });

        // Let the holder traverse inlet-trunk → pipe → outlet-trunk and be caught by the outlet.
        var caught = false;
        for (var step = 0; step < 30 && !caught; step++)
        {
            await pair.RunTicksSync(2);
            await server.WaitAssertion(() =>
            {
                caught = containerSys.TryGetContainer(outlet, DisposalOutletSystem.HeldContainerId, out var held)
                         && held.Contains(item);
            });
        }

        await server.WaitAssertion(() =>
        {
            // Caught and pending: the item rode the network to the outlet and is being held for
            // the open animation — NOT thrown back at the inlet, NOT expelled on arrival.
            Assert.That(caught, Is.True, "item never reached the outlet's catch buffer (ejected early?)");

            var comp = em.GetComponent<DisposalOutletComponent>(outlet);
            Assert.That(comp.PendingExpelAt, Is.Not.EqualTo(TimeSpan.Zero),
                "the outlet should be mid-animation with an eject pending, not already expelled");

            var phys = em.GetComponent<PhysicsComponent>(item);
            Assert.That(phys.LinearVelocity.X, Is.EqualTo(0f).Within(0.001f),
                "the caught item must not be moving until the animation finishes");

            // Drive the expel (skips the 2s animation wait) and confirm it is thrown out East,
            // the outlet's own facing — not back West toward the pipe.
            outletSys.Expel((outlet, comp));

            Assert.That(containerSys.TryGetContainer(outlet, DisposalOutletSystem.HeldContainerId, out var held) && held.Contains(item),
                Is.False, "the item must leave the outlet's buffer when expelled");
            Assert.That(em.GetComponent<PhysicsComponent>(item).LinearVelocity.X, Is.GreaterThan(0f),
                "the expelled item must be thrown East, the outlet's facing direction");
        });
    }

    /// <summary>
    /// Focused outlet behaviour without the pipe run: when a holder exits the network on the
    /// outlet's tile, the outlet catches the contents and schedules an eject (animation first),
    /// rather than letting them be thrown immediately. Driving the expel then throws them out
    /// the outlet's own facing direction. This is the user's required ordering — "the animation
    /// should play then the entities should be expelled shortly after".
    /// </summary>
    [Test]
    public async Task OutletCatchesAnimatesThenExpelsInOwnDirection()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var outletSys = em.System<DisposalOutletSystem>();
        var disposalHolderSys = em.System<DisposalHolderSystem>();
        var containerSys = em.System<SharedContainerSystem>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var outlet = em.SpawnEntity("DisposalOutletDummy", testMap.GridCoords);
            // Outlet ejects East (LocalRotation 90°).
            xs.SetLocalRotation(outlet, Angle.FromDegrees(90));

            var item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var holderUid = em.SpawnEntity("DisposalHolder", testMap.GridCoords);
            var holder = em.GetComponent<DisposalHolderComponent>(holderUid);

            // Load the holder and simulate it exiting the network on the outlet's tile.
            Assert.That(containerSys.Insert(item, holder.Container), Is.True);
            disposalHolderSys.Exit((holderUid, holder));

            // The outlet caught the contents (the holder is consumed) and is animating, with the
            // eject pending — the item is buffered and stationary, not thrown.
            Assert.That(em.EntityExists(holderUid), Is.False, "the spent holder should be deleted");

            var comp = em.GetComponent<DisposalOutletComponent>(outlet);
            Assert.That(comp.PendingExpelAt, Is.Not.EqualTo(TimeSpan.Zero), "an eject should be pending after the catch");
            Assert.That(containerSys.TryGetContainer(outlet, DisposalOutletSystem.HeldContainerId, out var held) && held.Contains(item),
                Is.True, "the caught item should sit in the outlet's buffer during the animation");
            Assert.That(em.GetComponent<PhysicsComponent>(item).LinearVelocity, Is.EqualTo(Vector2.Zero),
                "the item must not move until the animation finishes");

            // Animation done → expel: thrown out the outlet's facing (East = +X).
            outletSys.Expel((outlet, comp));

            Assert.Multiple(() =>
            {
                Assert.That(containerSys.TryGetContainer(outlet, DisposalOutletSystem.HeldContainerId, out var afterHeld) && afterHeld.Contains(item),
                    Is.False, "the item must leave the buffer when expelled");
                Assert.That(em.GetComponent<PhysicsComponent>(item).LinearVelocity.X, Is.GreaterThan(0f),
                    "the expelled item must be thrown East, the outlet's facing direction");
                Assert.That(em.GetComponent<PhysicsComponent>(item).CanCollide, Is.True,
                    "collision must be restored on the expelled item");
            });
        });
    }

    /// <summary>
    /// An entity taken in is parked in the inlet's holding buffer rather than flushed
    /// instantly — it sits in the world-less <c>disposal_inlet_held</c> container while
    /// the charge timer runs. This is what makes walk-ins fluid (the entity leaves physics
    /// immediately, no bounce) while still gating the actual flush behind the charge cooldown.
    /// </summary>
    [Test]
    public async Task InletHoldsBeforeFlushing()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var containerSys = em.System<SharedContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var inletComp = em.GetComponent<DisposalInletComponent>(inlet);

            // Conveyor delivery bypasses the direction check, so the item need not be
            // offset onto the mouth tile for this behavioural test.
            Assert.That(inletSys.TryHold((inlet, inletComp), item, bypassDirection: true), Is.True);

            // Held, not yet flushed: it lives in the holding buffer.
            Assert.That(containerSys.TryGetContainer(inlet, DisposalInletSystem.HeldContainerId, out var held), Is.True);
            Assert.That(held!.ContainedEntities, Contains.Item(item));
        });
    }

    /// <summary>
    /// Multiple entities taken in during the same charge window coalesce into a single holder
    /// on flush — mirrors vg13's chute batching contents and flushing them together, and means
    /// the many contacts one walk-in generates can't spam the network.
    /// </summary>
    [Test]
    public async Task InletBatchesMultipleHeldIntoOneHolder()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var xs = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var trunk = em.SpawnEntity("DisposalTrunk", testMap.GridCoords);
            var basePos = xs.GetWorldPosition(inlet);
            Place(em, xs, trunk, basePos, new Vector2(0, 0), 90);
            Place(em, xs, inlet, basePos, new Vector2(0, 0), 0);

            var first = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var second = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var inletComp = em.GetComponent<DisposalInletComponent>(inlet);

            Assert.That(inletSys.TryHold((inlet, inletComp), first, bypassDirection: true), Is.True);
            Assert.That(inletSys.TryHold((inlet, inletComp), second, bypassDirection: true), Is.True);

            Assert.That(inletSys.CompleteFlush((inlet, inletComp)), Is.True);

            // Both items should ride a single shared holder — verify each links to the same one.
            Assert.That(em.TryGetComponent<BeingDisposedComponent>(first, out var firstDisposed), Is.True,
                "first flushed item must be attached to a disposal holder");
            Assert.That(em.TryGetComponent<BeingDisposedComponent>(second, out var secondDisposed), Is.True,
                "second flushed item must be attached to a disposal holder");
            Assert.That(firstDisposed.Holder, Is.EqualTo(secondDisposed.Holder), "both items should ride one holder");

            var holderComp = em.GetComponent<DisposalHolderComponent>(firstDisposed.Holder);
            Assert.That(holderComp.Container.ContainedEntities, Does.Contain(first).And.Contain(second));
        });
    }

    /// <summary>
    /// An unanchored inlet cannot take anything in — it is not a valid intake until it is
    /// bolted to the deck plate.
    /// </summary>
    [Test]
    public async Task UnanchoredInletRejectsIntake()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var xformSys = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);

            xformSys.Unanchor(inlet, em.GetComponent<TransformComponent>(inlet));

            var inletComp = em.GetComponent<DisposalInletComponent>(inlet);
            Assert.That(inletSys.TryHold((inlet, inletComp), item, bypassDirection: true), Is.False);
        });
    }

    /// <summary>
    /// The inlet predicate mirrors <see cref="Content.Shared.Disposal.Unit.SharedDisposalUnitSystem"/>'s
    /// insertion rule — only items and mob-state entities qualify. Inert structures bounce off.
    /// </summary>
    [Test]
    public async Task InletRejectsNonItemNonMob()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var inert = em.SpawnEntity("DisposalInertDummy", testMap.GridCoords);

            var inletComp = em.GetComponent<DisposalInletComponent>(inlet);
            Assert.That(inletSys.TryHold((inlet, inletComp), inert, bypassDirection: true), Is.False);
        });
    }

    /// <summary>
    /// A walk-in/throw is only taken in from the inlet's MOUTH — the side the inlet FACES
    /// (<c>LocalRotation</c>), set in-game with the Rotate verb. This is the 180°-corrected
    /// behaviour: the mouth is the inlet's own facing, mirroring vg13's
    /// <c>dir == get_dir(src, AM)</c>. The unrotated dummy faces <see cref="Direction.South"/>,
    /// so only an entity to its south is taken in.
    /// </summary>
    [Test]
    public async Task InletIntakesOnlyFromOwnFacingSide()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var xformSys = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            // A fresh inlet per case: TryHold parks the entity and opens a flush window,
            // so reusing one would batch the cases together instead of isolating direction.
            void AssertMouthIntake(Direction from, bool expected)
            {
                var offset = from switch
                {
                    Direction.South => new Vector2(0, -1),
                    Direction.North => new Vector2(0, 1),
                    Direction.East => new Vector2(1, 0),
                    Direction.West => new Vector2(-1, 0),
                    _ => Vector2.Zero,
                };

                var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
                var item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
                var comp = em.GetComponent<DisposalInletComponent>(inlet);

                // Anchoring snaps the inlet to its tile centre, so place the item exactly one
                // tile off the inlet's *actual* centre to get a clean cardinal approach, the
                // way a mob on the next tile would arrive.
                xformSys.SetWorldPosition(item, xformSys.GetWorldPosition(inlet) + offset);

                Assert.That(inletSys.TryHold((inlet, comp), item), Is.EqualTo(expected),
                    $"intake from the {from} side");
            }

            // Unrotated inlet faces South → mouth is South.
            AssertMouthIntake(Direction.South, expected: true);
            AssertMouthIntake(Direction.North, expected: false);
            AssertMouthIntake(Direction.East, expected: false);
            AssertMouthIntake(Direction.West, expected: false);
        });
    }

    /// <summary>
    /// Conveyor-delivered entities (<c>bypassDirection</c>) are taken in regardless of which
    /// side they arrive from — mirrors vg13's <c>conveyor_act</c>, which ignores direction
    /// where Bumped() would enforce it. Same item, same non-mouth side: rejected as a walk-in,
    /// accepted as a conveyor delivery.
    /// </summary>
    [Test]
    public async Task InletConveyorDeliveryBypassesDirection()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var xformSys = em.System<SharedTransformSystem>();

        await server.WaitAssertion(() =>
        {
            // North of a south-facing inlet is the NON-mouth side (mouth is South): a walk-in
            // here is rejected. Place the item one tile north of the inlet's actual centre.
            var rejectInlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var walkIn = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            xformSys.SetWorldPosition(walkIn, xformSys.GetWorldPosition(rejectInlet) + new Vector2(0, 1));
            var rejectComp = em.GetComponent<DisposalInletComponent>(rejectInlet);
            Assert.That(inletSys.TryHold((rejectInlet, rejectComp), walkIn), Is.False,
                "walk-in from the non-mouth side must be rejected");

            // Same geometry, but flagged as conveyor delivery: taken in regardless.
            var acceptInlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var conveyed = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            xformSys.SetWorldPosition(conveyed, xformSys.GetWorldPosition(acceptInlet) + new Vector2(0, 1));
            var acceptComp = em.GetComponent<DisposalInletComponent>(acceptInlet);
            Assert.That(inletSys.TryHold((acceptInlet, acceptComp), conveyed, bypassDirection: true), Is.True,
                "conveyor delivery must ignore the approach side");
        });
    }

    /// <summary>
    /// Both the inlet and the outlet must be solid (vg13 density=1): a hard fixture on a
    /// mob-blocking collision layer so players and mobs cannot walk over them.
    /// </summary>
    [Test]
    public async Task InletAndOutletAreDense()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            void AssertDense(string proto)
            {
                var ent = em.SpawnEntity(proto, testMap.GridCoords);

                Assert.That(em.TryGetComponent<FixturesComponent>(ent, out var fixtures), Is.True,
                    $"{proto} should have a Fixtures component");

                var blocksMobs = fixtures!.Fixtures.Values.Any(f =>
                    f.Hard && (f.CollisionLayer & (int) CollisionGroup.MidImpassable) != 0);

                Assert.That(blocksMobs, Is.True,
                    $"{proto} must have a hard fixture on a mob-blocking layer so mobs can't walk over it");
                Assert.That(em.GetComponent<PhysicsComponent>(ent).CanCollide, Is.True,
                    $"{proto} must be collidable while anchored");
            }

            AssertDense("DisposalInlet");
            AssertDense("DisposalOutlet");
        });
    }

    /// <summary>
    /// The inlet must collide with items (and thrown items) too, not just mobs — its fixture
    /// layer needs an <c>Impassable</c>/<c>HighImpassable</c> bit that item fixture masks
    /// target. The bundled <c>MachineLayer</c> omits these, so items would phase through and
    /// never register the StartCollide/throw hit that drives intake.
    /// </summary>
    [Test]
    public async Task InletCollidesWithItems()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInlet", testMap.GridCoords);
            Assert.That(em.TryGetComponent<FixturesComponent>(inlet, out var fixtures), Is.True);

            const int itemMask = (int) (CollisionGroup.Impassable | CollisionGroup.HighImpassable);
            var collidesWithItems = fixtures!.Fixtures.Values.Any(f =>
                f.Hard && (f.CollisionLayer & itemMask) != 0);

            Assert.That(collidesWithItems, Is.True,
                "DisposalInlet must have a hard fixture on a layer items collide with, " +
                "or thrown/conveyed items will phase through instead of being ingested");
        });
    }

    /// <summary>
    /// DIAGNOSTIC repro of the user's report: a straight NORTH-bound line (inlet+trunk feeding
    /// north, pipe, outlet+trunk) with the outlet facing NORTH must expel north — out its own
    /// face, away from the pipe — not back south. The arrival direction here is parallel to the
    /// outlet's facing (both N/S), which is the configuration the user saw fail.
    /// </summary>
    [Test]
    public async Task OutletExpelsNorthInStraightNorthboundLine()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();
        var outletSys = em.System<DisposalOutletSystem>();
        var containerSys = em.System<SharedContainerSystem>();
        var xs = em.System<SharedTransformSystem>();

        EntityUid outlet = default, item = default;

        await server.WaitAssertion(() =>
        {
            // A vertical 3-tile column.
            var mapSys = em.System<SharedMapSystem>();
            for (var i = 0; i < 3; i++)
                mapSys.SetTile(testMap.Grid.Owner, testMap.Grid.Comp, testMap.GridCoords.Offset(new Vector2(0, i)), testMap.Tile.Tile);

            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var inletTrunk = em.SpawnEntity("DisposalTrunk", testMap.GridCoords);
            var pipe = em.SpawnEntity("DisposalPipe", testMap.GridCoords);
            outlet = em.SpawnEntity("DisposalOutletDummy", testMap.GridCoords);
            var outletTrunk = em.SpawnEntity("DisposalTrunk", testMap.GridCoords);

            var basePos = xs.GetWorldPosition(inlet);

            // North = 180°, South = 0° (LocalRotation 0 faces South in SS14).
            Place(em, xs, inletTrunk, basePos, new Vector2(0, 0), 180);  // trunk → North (into pipe)
            Place(em, xs, inlet, basePos, new Vector2(0, 0), 0);         // inlet mouth (unused)
            Place(em, xs, pipe, basePos, new Vector2(0, 1), 0);          // straight N-S
            Place(em, xs, outletTrunk, basePos, new Vector2(0, 2), 0);   // trunk → South (into pipe)
            Place(em, xs, outlet, basePos, new Vector2(0, 2), 180);      // outlet faces North

            item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var comp = em.GetComponent<DisposalInletComponent>(inlet);
            inletSys.TryHold((inlet, comp), item, bypassDirection: true);
            Assert.That(inletSys.CompleteFlush((inlet, comp)), Is.True);

            Assert.That(em.TryGetComponent<BeingDisposedComponent>(item, out var beingDisposed), Is.True,
                "flushed item must be attached to a disposal holder");
            var holder = em.GetComponent<DisposalHolderComponent>(beingDisposed.Holder);
            Assert.That(holder.CurrentDirection, Is.EqualTo(Direction.North), "fresh holder should head north into the pipe");
        });

        var caught = false;
        for (var step = 0; step < 30 && !caught; step++)
        {
            await pair.RunTicksSync(2);
            await server.WaitAssertion(() =>
            {
                caught = containerSys.TryGetContainer(outlet, DisposalOutletSystem.HeldContainerId, out var held)
                         && held.Contains(item);
            });
        }

        await server.WaitAssertion(() =>
        {
            var outletDir = em.GetComponent<TransformComponent>(outlet).LocalRotation.GetCardinalDir();
            Assert.That(caught, Is.True,
                $"item never reached the outlet's catch buffer (outlet faces {outletDir})");

            var comp = em.GetComponent<DisposalOutletComponent>(outlet);
            outletSys.Expel((outlet, comp));

            var vel = em.GetComponent<PhysicsComponent>(item).LinearVelocity;
            Assert.That(vel.Y, Is.GreaterThan(0f),
                $"expelled item should be thrown NORTH (+Y); outlet faces {outletDir}, velocity was {vel}");
            Assert.That(MathF.Abs(vel.X), Is.LessThan(MathF.Abs(vel.Y)),
                $"throw should be mostly vertical; outlet faces {outletDir}, velocity was {vel}");
        });
    }

    /// <summary>
    /// Regression for the wall-ricochet report: the expelled toss must be a short, bounded lob
    /// (vg13 <c>throw_at(target, 3, 1)</c>), not a full-speed throw that slides across the room.
    /// The item is launched north over open floor and must come to rest a few tiles out — north
    /// of the outlet and within ThrowDistance + a slide margin — so that near a wall it settles
    /// against it instead of rocketing in and bouncing back behind the outlet. Friction
    /// compensation is what bounds the slide; without it the item kept its launch speed and flew.
    /// </summary>
    [Test]
    public async Task OutletTossIsShortAndBounded()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var outletSys = em.System<DisposalOutletSystem>();
        var disposalHolderSys = em.System<DisposalHolderSystem>();
        var containerSys = em.System<SharedContainerSystem>();
        var xs = em.System<SharedTransformSystem>();

        EntityUid outlet = default, item = default;
        float outletY = 0f, throwDistance = 0f;

        await server.WaitAssertion(() =>
        {
            // A long open floor strip to the north so the toss has room to travel and settle.
            var mapSys = em.System<SharedMapSystem>();
            for (var i = 0; i < 10; i++)
                mapSys.SetTile(testMap.Grid.Owner, testMap.Grid.Comp, testMap.GridCoords.Offset(new Vector2(0, i)), testMap.Tile.Tile);

            outlet = em.SpawnEntity("DisposalOutletDummy", testMap.GridCoords);
            xs.SetLocalRotation(outlet, Angle.FromDegrees(180)); // faces North
            outletY = xs.GetWorldPosition(outlet).Y;
            throwDistance = em.GetComponent<DisposalOutletComponent>(outlet).ThrowDistance;

            item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var holderUid = em.SpawnEntity("DisposalHolder", testMap.GridCoords);
            var holder = em.GetComponent<DisposalHolderComponent>(holderUid);

            Assert.That(containerSys.Insert(item, holder.Container), Is.True);
            disposalHolderSys.Exit((holderUid, holder));

            var comp = em.GetComponent<DisposalOutletComponent>(outlet);
            outletSys.Expel((outlet, comp));
        });

        // Let the toss play out and friction bring it to rest.
        var atRest = false;
        for (var step = 0; step < 90 && !atRest; step++)
        {
            await pair.RunTicksSync(3);
            await server.WaitAssertion(() =>
            {
                atRest = em.GetComponent<PhysicsComponent>(item).LinearVelocity.LengthSquared() < 0.01f;
            });
        }

        await server.WaitAssertion(() =>
        {
            var finalY = xs.GetWorldPosition(item).Y;
            var travelled = finalY - outletY;

            Assert.That(travelled, Is.GreaterThan(0.2f),
                $"item should land NORTH of the outlet, not behind it (travelled {travelled:0.00} tiles)");
            // vg13 lobs ~3 tiles; allow a slide margin but it must NOT cross the whole strip.
            Assert.That(travelled, Is.LessThan(throwDistance + 3f),
                $"toss should be short and bounded (~{throwDistance} tiles), but item travelled {travelled:0.00} tiles");
        });
    }
}

#nullable enable annotations
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._VG.Disposal;
using Content.Server.Disposal.Unit;
using Content.Shared._VG.Disposal;
using Content.Shared.Disposal.Tube;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG.Disposal;

[TestFixture]
[TestOf(typeof(DisposalInletComponent))]
[TestOf(typeof(DisposalOutletComponent))]
public sealed class DisposalInletOutletTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: DisposalInletDummy
  components:
  - type: DisposalEntry
  - type: DisposalTube
  - type: DisposalInlet
    tags:
    - testtag
  - type: Transform
    anchored: true

- type: entity
  id: DisposalOutletDummy
  components:
  - type: DisposalEntry
  - type: DisposalTube
  - type: DisposalOutlet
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

- type: entity
  id: DisposalInertDummy # neither Item nor MobState — must be rejected
  components:
  - type: Transform
";

    /// <summary>
    /// The inlet must be a recognised disposal tube + entry so it plugs into
    /// the existing pipe network exactly like a vanilla DisposalTrunk.
    /// </summary>
    [Test]
    public async Task InletIsTubeAndEntry()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            Assert.Multiple(() =>
            {
                Assert.That(em.HasComponent<DisposalInletComponent>(inlet), Is.True);
                Assert.That(em.HasComponent<DisposalEntryComponent>(inlet), Is.True);
                Assert.That(em.HasComponent<Content.Server.Disposal.Tube.DisposalTubeComponent>(inlet), Is.True);
            });
        });
    }

    /// <summary>
    /// The outlet must be a recognised disposal tube + entry so arriving holders
    /// reach the vanilla exit-on-arrival branch in <see cref="DisposableSystem.ExitDisposals"/>.
    /// </summary>
    [Test]
    public async Task OutletIsTubeAndEntry()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var outlet = em.SpawnEntity("DisposalOutletDummy", testMap.GridCoords);
            Assert.Multiple(() =>
            {
                Assert.That(em.HasComponent<DisposalOutletComponent>(outlet), Is.True);
                Assert.That(em.HasComponent<DisposalEntryComponent>(outlet), Is.True);
                Assert.That(em.HasComponent<Content.Server.Disposal.Tube.DisposalTubeComponent>(outlet), Is.True);
            });
        });
    }

    /// <summary>
    /// Calling <see cref="DisposalInletSystem.TryIntake"/> with an item should
    /// spawn a holder, swallow the item into the holder's container, and put
    /// that holder inside the inlet's tube container. The holder also receives
    /// the inlet's configured routing tags so downstream routers can see them.
    /// </summary>
    [Test]
    public async Task InletPullsItemIntoHolderAndStampsTags()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var item = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);

            var inletComp = em.GetComponent<DisposalInletComponent>(inlet);
            Assert.That(inletSys.TryIntake((inlet, inletComp), item), Is.True);

            // Holder lives in the inlet tube's container — synchronous, no tick wait needed.
            var tube = em.GetComponent<Content.Server.Disposal.Tube.DisposalTubeComponent>(inlet);
            Assert.That(tube.Contents.ContainedEntities, Has.Count.EqualTo(1));

            var holder = tube.Contents.ContainedEntities[0];
            Assert.That(em.HasComponent<DisposalHolderComponent>(holder), Is.True);

            var holderComp = em.GetComponent<DisposalHolderComponent>(holder);
            Assert.Multiple(() =>
            {
                Assert.That(holderComp.Container.ContainedEntities, Contains.Item(item));
                // Inlet's "testtag" must be stamped onto the holder so routers can match.
                Assert.That(holderComp.Tags, Contains.Item("testtag"));
            });
        });
    }

    /// <summary>
    /// The intake cooldown blocks a second pull within the cooldown window.
    /// Without it, a stationary entity sitting on the inlet's StepTrigger would
    /// re-trigger every tick and spam the network.
    /// </summary>
    [Test]
    public async Task InletEnforcesCooldown()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var inletSys = em.System<DisposalInletSystem>();

        await server.WaitAssertion(() =>
        {
            var inlet = em.SpawnEntity("DisposalInletDummy", testMap.GridCoords);
            var first = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);
            var second = em.SpawnEntity("DisposalItemDummy", testMap.GridCoords);

            var inletComp = em.GetComponent<DisposalInletComponent>(inlet);
            Assert.That(inletSys.TryIntake((inlet, inletComp), first), Is.True);
            Assert.That(inletSys.TryIntake((inlet, inletComp), second), Is.False);
        });
    }

    /// <summary>
    /// An unanchored inlet cannot pull anything in — it is not a valid network
    /// entry point until it is bolted to the deck plate.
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
            Assert.That(inletSys.TryIntake((inlet, inletComp), item), Is.False);
        });
    }

    /// <summary>
    /// The inlet predicate mirrors <see cref="SharedDisposalUnitSystem.CanInsert"/> —
    /// only items and mob-state entities qualify. Inert structures bounce off.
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
            Assert.That(inletSys.TryIntake((inlet, inletComp), inert), Is.False);
        });
    }
}

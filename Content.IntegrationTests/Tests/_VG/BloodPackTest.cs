using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._VG.Medical;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Integration tests for the BloodPack item (issue #143).
/// Verifies that a BloodPack entity spawns, holds 200u, and exposes blood-type metadata.
/// </summary>
[TestFixture]
[TestOf(typeof(BloodPackComponent))]
public sealed class BloodPackTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutionContainer = default!;

    [Test]
    public async Task BloodPackSpawnsWithCorrectVolume()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BloodPack");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "BloodPack entity should exist after spawn.");

            Assert.That(SEntMan.TryGetComponent<BloodPackComponent>(uid, out var packComp), Is.True,
                "BloodPack entity should have BloodPackComponent.");

            Assert.That(packComp!.Cut, Is.False, "Freshly spawned pack should not be cut.");
            Assert.That(packComp.Holes, Is.EqualTo(0), "Freshly spawned pack should have 0 holes.");

            // Verify the solution exists and holds 200u.
            Assert.That(_solutionContainer.TryGetSolution(uid, "solution", out _, out var solution), Is.True,
                "BloodPack should have a solution named 'solution'.");

            Assert.That(solution!.MaxVolume, Is.EqualTo(Content.Shared.FixedPoint.FixedPoint2.New(200)),
                "BloodPack max volume should be 200u.");

            Assert.That(solution.Volume, Is.EqualTo(Content.Shared.FixedPoint.FixedPoint2.New(200)),
                "Freshly spawned BloodPack should contain 200u.");
        });
    }

    [Test]
    public async Task BloodPackHasBloodTypeMetadata()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BloodPack");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodPackComponent>(uid, out var packComp), Is.True,
                "BloodPack entity should have BloodPackComponent.");

            // The prototype sets BloodType = "O+".
            Assert.That(packComp!.BloodType, Is.EqualTo("O+"),
                "BloodPack blood type should match prototype default.");
        });
    }

    [Test]
    public async Task BloodPackHasFitsInIVDripComponent()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BloodPack");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<FitsInIVDripComponent>(uid), Is.True,
                "BloodPack should have FitsInIVDripComponent for IV drip compatibility.");
        });
    }

    [Test]
    public async Task BloodPackPokedBySharpItemGainsHole()
    {
        EntityUid pack = default;
        EntityUid knife = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            pack = SSpawn("BloodPack");
            knife = SSpawn("KitchenKnife");
            user = SSpawn("MobHuman");

            var ev = new InteractUsingEvent(user, knife, pack, default(EntityCoordinates));
            SEntMan.EventBus.RaiseLocalEvent(pack, ev);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodPackComponent>(pack, out var comp), Is.True);
            Assert.That(comp!.Holes, Is.EqualTo(1), "Poking a blood pack with a sharp item should add a hole.");
            Assert.That(comp.Cut, Is.False, "Poking should not transition the pack to cut.");
        });
    }

    [Test]
    public async Task BloodPackAttackedBySharpItemIsRipped()
    {
        EntityUid pack = default;
        EntityUid knife = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            pack = SSpawn("BloodPack");
            knife = SSpawn("KitchenKnife");
            user = SSpawn("MobHuman");

            var ev = new AttackedEvent(knife, user, SEntMan.GetComponent<TransformComponent>(pack).Coordinates);
            SEntMan.EventBus.RaiseLocalEvent(pack, ev);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodPackComponent>(pack, out var comp), Is.True);
            Assert.That(comp!.Cut, Is.True, "Attacking a blood pack with a sharp item should rip it open.");
            Assert.That(comp.Holes, Is.EqualTo(0), "Ripped pack should reset hole count.");
        });
    }

    [Test]
    public async Task BloodPackIsSyringeCompatible()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BloodPack");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<DrawableSolutionComponent>(uid), Is.True,
                "BloodPack should have DrawableSolution so syringes can extract reagents.");
            Assert.That(SEntMan.HasComponent<InjectableSolutionComponent>(uid), Is.True,
                "BloodPack should have InjectableSolution so syringes can add reagents.");
        });
    }

    [Test]
    public async Task BloodPackRipSetsAppearanceCut()
    {
        EntityUid pack = default;
        EntityUid knife = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            pack = SSpawn("BloodPack");
            knife = SSpawn("KitchenKnife");
            user = SSpawn("MobHuman");

            var ev = new AttackedEvent(knife, user, SEntMan.GetComponent<TransformComponent>(pack).Coordinates);
            SEntMan.EventBus.RaiseLocalEvent(pack, ev);
        });

        await Server.WaitAssertion(() =>
        {
            var appearance = SEntMan.System<SharedAppearanceSystem>();
            Assert.That(appearance.TryGetData<bool>(pack, BloodPackVisuals.Cut, out var cut), Is.True,
                "Ripping should publish a Cut appearance flag.");
            Assert.That(cut, Is.True, "Ripped pack should have Cut=true in appearance data.");
        });
    }

    [Test]
    public async Task BloodPackNonSharpItemDoesNothing()
    {
        EntityUid pack = default;
        EntityUid wrench = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            pack = SSpawn("BloodPack");
            wrench = SSpawn("Wrench");
            user = SSpawn("MobHuman");

            var interactEv = new InteractUsingEvent(user, wrench, pack, default(EntityCoordinates));
            SEntMan.EventBus.RaiseLocalEvent(pack, interactEv);

            var attackEv = new AttackedEvent(wrench, user, SEntMan.GetComponent<TransformComponent>(pack).Coordinates);
            SEntMan.EventBus.RaiseLocalEvent(pack, attackEv);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodPackComponent>(pack, out var comp), Is.True);
            Assert.That(comp!.Holes, Is.EqualTo(0), "Non-sharp interact should not add holes.");
            Assert.That(comp.Cut, Is.False, "Non-sharp attack should not rip the pack.");
        });
    }
}

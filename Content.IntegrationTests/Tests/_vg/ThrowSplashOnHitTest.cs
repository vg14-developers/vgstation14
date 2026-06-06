#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Fluids;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Content.Shared.Throwing;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the beaker throw-impact splash port. vg13 parity:
/// <c>spill_reagents(hit_atom)</c> in <c>code/game/objects/breakable.dm:81</c>.
/// A filled beaker thrown at a mob splashes a fill-scaled portion of its reagents
/// onto that mob; empty beakers and non-mob targets are unaffected.
/// </summary>
[TestFixture]
[TestOf(typeof(ThrowSplashOnHitSystem))]
public sealed class ThrowSplashOnHitTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutions = default!;

    private const string Solution = "beaker";

    /// <summary>
    /// Builds a <see cref="ThrowDoHitEvent"/> for <paramref name="thrown"/> hitting
    /// <paramref name="target"/> and raises it on the thrown entity, matching how
    /// <c>ThrownItemSystem.ThrowCollideInteraction</c> dispatches a real throw hit.
    /// </summary>
    private void RaiseThrowHit(EntityUid thrown, EntityUid target)
    {
        var thrownComp = SEntMan.EnsureComponent<ThrownItemComponent>(thrown);
        var ev = new ThrowDoHitEvent(thrown, target, thrownComp);
        SEntMan.EventBus.RaiseLocalEvent(thrown, ref ev, true);
    }

    /// <summary>
    /// A filled beaker thrown at a mob loses reagent (it was splashed onto the mob),
    /// capped at the spillable's per-hit limit so a full beaker doesn't dump everything.
    /// </summary>
    [Test]
    public async Task FilledBeakerSplashesOnMobHit()
    {
        EntityUid beaker = default;
        EntityUid mob = default;
        FixedPoint2 maxSpill = default;
        FixedPoint2 volumeBefore = default;

        await Server.WaitPost(() =>
        {
            beaker = SSpawn("Beaker");
            mob = SSpawn("MobHuman");

            maxSpill = SEntMan.GetComponent<SpillableComponent>(beaker).MaxMeleeSpillAmount;

            Assert.That(_solutions.TryGetSolution(beaker, Solution, out var soln, out _), Is.True);
            // Fill above the per-hit cap so the split is the cap, not the whole beaker.
            _solutions.TryAddReagent(soln!.Value, "Water", maxSpill + FixedPoint2.New(10), out _);
            volumeBefore = SEntMan.GetComponent<SolutionComponent>(soln.Value.Owner).Solution.Volume;

            RaiseThrowHit(beaker, mob);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_solutions.TryGetSolution(beaker, Solution, out var soln, out var solution), Is.True);
            Assert.That(solution!.Volume, Is.EqualTo(volumeBefore - maxSpill),
                "Beaker should have lost exactly the per-hit splash amount onto the mob.");
        });
    }

    /// <summary>
    /// A partially-filled beaker (below the per-hit cap) splashes all of its contents.
    /// </summary>
    [Test]
    public async Task PartialBeakerSplashesAllItHas()
    {
        EntityUid beaker = default;
        EntityUid mob = default;

        await Server.WaitPost(() =>
        {
            beaker = SSpawn("Beaker");
            mob = SSpawn("MobHuman");

            Assert.That(_solutions.TryGetSolution(beaker, Solution, out var soln, out _), Is.True);
            _solutions.TryAddReagent(soln!.Value, "Water", FixedPoint2.New(5), out _);

            RaiseThrowHit(beaker, mob);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_solutions.TryGetSolution(beaker, Solution, out _, out var solution), Is.True);
            Assert.That(solution!.Volume, Is.EqualTo(FixedPoint2.Zero),
                "A beaker holding less than the cap should splash all of its contents onto the mob.");
        });
    }

    /// <summary>
    /// An empty beaker thrown at a mob is unaffected — no error, no spurious split.
    /// </summary>
    [Test]
    public async Task EmptyBeakerDoesNothing()
    {
        EntityUid beaker = default;
        EntityUid mob = default;

        await Server.WaitPost(() =>
        {
            beaker = SSpawn("Beaker");
            mob = SSpawn("MobHuman");

            Assert.That(_solutions.TryGetSolution(beaker, Solution, out _, out var solution), Is.True);
            Assert.That(solution!.Volume, Is.EqualTo(FixedPoint2.Zero), "Beaker should start empty.");

            RaiseThrowHit(beaker, mob);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_solutions.TryGetSolution(beaker, Solution, out _, out var solution), Is.True);
            Assert.That(solution!.Volume, Is.EqualTo(FixedPoint2.Zero),
                "An empty beaker should remain empty (nothing to splash).");
        });
    }

    /// <summary>
    /// A filled beaker thrown at a non-mob (another beaker) does not lose reagent —
    /// the splash is scoped to mobs; floor/object spilling is handled elsewhere.
    /// </summary>
    [Test]
    public async Task NonMobTargetDoesNotSplash()
    {
        EntityUid beaker = default;
        EntityUid otherBeaker = default;
        FixedPoint2 volumeBefore = default;

        await Server.WaitPost(() =>
        {
            beaker = SSpawn("Beaker");
            otherBeaker = SSpawn("Beaker");

            Assert.That(_solutions.TryGetSolution(beaker, Solution, out var soln, out _), Is.True);
            _solutions.TryAddReagent(soln!.Value, "Water", FixedPoint2.New(30), out _);
            volumeBefore = SEntMan.GetComponent<SolutionComponent>(soln.Value.Owner).Solution.Volume;

            RaiseThrowHit(beaker, otherBeaker);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            Assert.That(_solutions.TryGetSolution(beaker, Solution, out _, out var solution), Is.True);
            Assert.That(solution!.Volume, Is.EqualTo(volumeBefore),
                "Throwing a beaker at a non-mob should not splash any reagent off it.");
        });
    }
}

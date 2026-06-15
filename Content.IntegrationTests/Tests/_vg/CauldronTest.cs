#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._vg.Chemistry.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Rounding;
using Content.Shared.Verbs;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the vg13 cauldron / barrel reagent vessels: the per-reagent
/// fill overlay and the alt-click "Draw" verb that drains the vessel into a held container.
/// </summary>
[TestFixture]
[TestOf(typeof(DrawableReagentVesselComponent))]
public sealed class CauldronTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutions = default!;

    /// <summary>
    /// The cauldron's fill overlay must appear at ANY non-empty fill, not just when full.
    /// SolutionContainerVisualsSystem picks the visible level via RoundToLevels(fraction, 1,
    /// MaxFillLevels + 1), which returns 0 (overlay hidden) for every partial fill when
    /// MaxFillLevels is 1 — the single fill sprite would only show at exactly maxVol. So the
    /// cauldron must use MaxFillLevels >= 2. This pins that and verifies the rounding outcome.
    /// </summary>
    [Test]
    public async Task CauldronShowsFillOverlayAtPartialFill()
    {
        EntityUid cauldron = default;

        await Server.WaitPost(() =>
        {
            cauldron = SSpawn("Cauldron");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<SolutionContainerVisualsComponent>(cauldron, out var visuals),
                "Cauldron should have SolutionContainerVisualsComponent.");

            Assert.That(visuals!.MaxFillLevels, Is.GreaterThanOrEqualTo(2),
                "MaxFillLevels must be >= 2 or the overlay only shows at exactly maxVol (the bug).");
            Assert.That(visuals.FillBaseName, Is.EqualTo("cauldron-fill-"),
                "Fill base name should match the RSI states (cauldron-fill-1 / cauldron-fill-2).");

            var levels = visuals.MaxFillLevels + 1;

            // Empty -> hidden, any partial -> a visible level, full -> the top frame.
            Assert.That(ContentHelpers.RoundToLevels(0.0, 1, levels), Is.Zero,
                "An empty cauldron must hide the overlay.");
            Assert.That(ContentHelpers.RoundToLevels(0.1, 1, levels), Is.GreaterThanOrEqualTo(1),
                "A 10%-full cauldron must show the fill overlay (regression: was 0 with MaxFillLevels=1).");
            Assert.That(ContentHelpers.RoundToLevels(1.0, 1, levels), Is.EqualTo(visuals.MaxFillLevels),
                "A full cauldron uses the top fill frame, which must exist in the RSI.");
        });
    }

    /// <summary>
    /// Barrels reuse the cauldron base but have no reagent fill overlay in vg13, so they
    /// neutralise the inherited visuals with MaxFillLevels: 0.
    /// </summary>
    [Test]
    public async Task BarrelsHaveNoFillOverlay()
    {
        EntityUid metal = default;
        EntityUid wood = default;

        await Server.WaitPost(() =>
        {
            metal = SSpawn("BarrelMetal");
            wood = SSpawn("BarrelWood");
        });

        await Server.WaitAssertion(() =>
        {
            foreach (var (uid, name) in new[] { (metal, "BarrelMetal"), (wood, "BarrelWood") })
            {
                Assert.That(SEntMan.TryGetComponent<SolutionContainerVisualsComponent>(uid, out var visuals),
                    $"{name} should still carry the (neutralised) visuals component.");
                Assert.That(visuals!.MaxFillLevels, Is.Zero,
                    $"{name} should have no fill overlay (MaxFillLevels 0).");
            }
        });
    }

    /// <summary>
    /// The cauldron and both barrels (and the prefilled cauldron variants) inherit the
    /// alt-click draw behaviour from the Cauldron base.
    /// </summary>
    [Test]
    public async Task CauldronFamilyIsDrawable()
    {
        var ids = new[] { "Cauldron", "CauldronWitch", "CauldronLaundromat", "BarrelMetal", "BarrelWood" };
        var spawned = new List<(EntityUid Uid, string Id)>();

        await Server.WaitPost(() =>
        {
            foreach (var id in ids)
                spawned.Add((SSpawn(id), id));
        });

        await Server.WaitAssertion(() =>
        {
            foreach (var (uid, id) in spawned)
            {
                Assert.That(SEntMan.HasComponent<DrawableReagentVesselComponent>(uid),
                    $"{id} should have DrawableReagentVesselComponent (alt-click draw).");
                Assert.That(SEntMan.HasComponent<DrainableSolutionComponent>(uid),
                    $"{id} must be drainable for the draw verb to work.");
            }
        });
    }

    /// <summary>
    /// Alt-clicking the cauldron with a held container exposes a Draw verb whose execution
    /// drains the vessel into the container — restoring vg13's non-help-intent drain path.
    /// </summary>
    [Test]
    public async Task AltVerbDrawsReagentsFromCauldron()
    {
        EntityUid cauldron = default;
        EntityUid beaker = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            cauldron = SSpawn("Cauldron");
            beaker = SSpawn("Beaker");
            user = SSpawn(null);

            // Seed the cauldron with 100u of water.
            Assert.That(_solutions.TryGetDrainableSolution(cauldron, out var tank, out _), Is.True,
                "Cauldron should have a drainable solution.");
            Assert.That(_solutions.TryAddReagent(tank!.Value, "Water", FixedPoint2.New(100), out _), Is.True,
                "Should be able to seed the cauldron with water.");
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            var cauldronBefore = SEntMan.GetComponent<SolutionComponent>(
                GetSolution(cauldron, drainable: true)).Solution.Volume;
            var beakerBefore = SEntMan.GetComponent<SolutionComponent>(
                GetSolution(beaker, drainable: false)).Solution.Volume;

            Assert.That(cauldronBefore, Is.EqualTo(FixedPoint2.New(100)), "Cauldron should start with 100u.");
            Assert.That(beakerBefore, Is.EqualTo(FixedPoint2.Zero), "Beaker should start empty.");

            // Gather the cauldron's alt-verbs as if alt-clicking it while holding the beaker.
            var ev = new GetVerbsEvent<AlternativeVerb>(
                user, cauldron, @using: beaker, hands: null,
                canInteract: true, canComplexInteract: true, canAccess: true,
                new List<VerbCategory>());
            SEntMan.EventBus.RaiseLocalEvent(cauldron, ev);

            Assert.That(ev.Verbs, Is.Not.Empty, "Holding a fillable container should expose a Draw alt-verb.");

            // Alt-click runs the highest-priority verb; the Draw verb is priority 10.
            ev.Verbs.First().Act?.Invoke();

            var cauldronAfter = SEntMan.GetComponent<SolutionComponent>(
                GetSolution(cauldron, drainable: true)).Solution.Volume;
            var beakerAfter = SEntMan.GetComponent<SolutionComponent>(
                GetSolution(beaker, drainable: false)).Solution.Volume;

            Assert.That(beakerAfter, Is.GreaterThan(FixedPoint2.Zero),
                "Reagents should have drained into the beaker.");
            Assert.That(cauldronAfter, Is.LessThan(cauldronBefore),
                "The cauldron should have lost the drawn reagents.");
            Assert.That(cauldronBefore - cauldronAfter, Is.EqualTo(beakerAfter - beakerBefore),
                "Reagents drawn out of the cauldron must equal what entered the beaker.");
        });
    }

    private EntityUid GetSolution(EntityUid uid, bool drainable)
    {
        if (drainable)
        {
            _solutions.TryGetDrainableSolution(uid, out var soln, out _);
            return soln!.Value.Owner;
        }

        _solutions.TryGetRefillableSolution(uid, out var refill, out _);
        return refill!.Value.Owner;
    }
}

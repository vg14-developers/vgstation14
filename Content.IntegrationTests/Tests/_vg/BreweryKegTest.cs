using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._vg.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the randomized brewery beer keg.
/// Verifies that a spawned keg rolls a randomized name and fills its tank solution,
/// mirroring vg13 <c>brewerybeerkeg/proc/makerandomkeg</c> (<c>reagent_dispenser.dm:392</c>).
/// </summary>
[TestFixture]
[TestOf(typeof(BreweryKegComponent))]
public sealed class BreweryKegTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutionContainer = default!;

    /// <summary>The keg renames itself away from the prototype default and fills its tank.</summary>
    [Test]
    public async Task BreweryKegRandomizesNameAndFill()
    {
        // Spawn a batch to exercise the random variant buckets and pools.
        const int batch = 40;
        var uids = new EntityUid[batch];

        await Server.WaitPost(() =>
        {
            for (var i = 0; i < batch; i++)
                uids[i] = SSpawn("BreweryBeerKeg");
        });

        await Server.WaitAssertion(() =>
        {
            foreach (var uid in uids)
            {
                Assert.That(SEntMan.TryGetComponent<BreweryKegComponent>(uid, out var keg), Is.True,
                    "Brewery keg should have a BreweryKeg component.");

                // The name should have been replaced by makerandomkeg (always ends in "beer keg").
                var name = SEntMan.GetComponent<MetaDataComponent>(uid).EntityName;
                Assert.That(name, Does.EndWith("beer keg"),
                    $"Keg should be renamed to a generated '... beer keg' name, got '{name}'.");
                Assert.That(name, Is.Not.EqualTo("beer keg"),
                    "Keg should have at least one name component prepended.");

                // The tank solution must exist and hold something (every variant fills either
                // the base chem, guaranteed reagents, or pool rolls).
                Assert.That(_solutionContainer.TryGetSolution(uid, keg!.Solution, out _, out var solution), Is.True,
                    $"Keg should have a '{keg.Solution}' solution.");
                Assert.That(solution!.Volume, Is.GreaterThan(FixedPoint2.Zero),
                    "Keg should be filled with reagents.");
                Assert.That(solution.Volume, Is.LessThanOrEqualTo(solution.MaxVolume),
                    "Keg fill must not exceed its max volume.");
            }
        });
    }

    /// <summary>The contraband variant carries vg13's lower danger / higher good chances.</summary>
    [Test]
    public async Task ContrabandKegHasContrabandChances()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BreweryBeerKegContraband");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BreweryKegComponent>(uid, out var keg), Is.True,
                "Contraband keg should have a BreweryKeg component.");
            // vg13 contraband: dangerchance 10, goodchance 65. reagent_dispenser.dm:523-524
            Assert.That(keg!.DangerChance, Is.EqualTo(10), "Contraband danger chance should be 10.");
            Assert.That(keg.GoodChance, Is.EqualTo(65), "Contraband good chance should be 65.");
        });
    }
}

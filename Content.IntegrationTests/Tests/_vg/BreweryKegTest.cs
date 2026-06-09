using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._vg.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction.Events;
using Content.Shared.Sprite;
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

    /// <summary>
    /// The keg renders an uncolored base plus a tinted "_colorbase" overlay, mirroring vg13
    /// (<c>reagent_dispenser.dm:486-489</c>): only the overlay is coloured, and it must match the
    /// chosen base. Without the overlay layer, kegs whose base has a transparent body (e.g.
    /// liquidtank) render a blank, untinted left half.
    /// </summary>
    [Test]
    public async Task BreweryKegTintsMatchingColorbaseOverlay()
    {
        // Spawn a batch so every base/overlay pair gets exercised by the random pick.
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
                Assert.That(SEntMan.TryGetComponent<RandomSpriteComponent>(uid, out var random), Is.True,
                    "Brewery keg should have a RandomSprite component.");

                var selected = random!.Selected;
                Assert.That(selected.ContainsKey("base"), Is.True, "Keg should select a 'base' layer.");
                Assert.That(selected.ContainsKey("color"), Is.True, "Keg should select a 'color' overlay layer.");

                var baseLayer = selected["base"];
                var colorLayer = selected["color"];

                // vg13 leaves the base icon_state untinted; only the overlay carries the random colour.
                Assert.That(baseLayer.Color, Is.Null, "The base layer must stay untinted.");
                Assert.That(colorLayer.Color, Is.Not.Null, "The colorbase overlay must be tinted.");

                // The overlay must be the chosen base's matching "_colorbase" companion.
                Assert.That(colorLayer.State, Is.EqualTo($"{baseLayer.State}_colorbase"),
                    $"Overlay '{colorLayer.State}' should match base '{baseLayer.State}'.");
            }
        });
    }

    /// <summary>
    /// Committing suicide on the keg drinks its contents and kills the victim with toxin loss,
    /// mirroring vg13 <c>brewerybeerkeg/suicide_act</c> (<c>reagent_dispenser.dm:509-512</c>,
    /// returns <c>SUICIDE_ACT_TOXLOSS</c>).
    /// </summary>
    [Test]
    public async Task BreweryKegSuicideAppliesToxin()
    {
        EntityUid keg = default;
        EntityUid victim = default;

        await Server.WaitPost(() =>
        {
            keg = SSpawn("BreweryBeerKeg");
            victim = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<BreweryKegSuicideComponent>(keg), Is.True,
                "Brewery keg should have a BreweryKegSuicide component.");

            var damageable = SEntMan.System<DamageableSystem>();
            Assert.That(SEntMan.TryGetComponent<DamageableComponent>(victim, out var damageComp), Is.True);
            var damageBefore = damageable.GetTotalDamage((victim, damageComp));

            // Raise the same event the suicide command raises on nearby static entities.
            var ev = new SuicideByEnvironmentEvent(victim);
            SEntMan.EventBus.RaiseLocalEvent(keg, ev);

            Assert.That(ev.Handled, Is.True, "The keg should handle the environmental suicide.");

            // vg13 returns SUICIDE_ACT_TOXLOSS -> the victim should have taken Poison (toxin) damage.
            var allDamage = damageable.GetAllDamage((victim, damageComp));
            Assert.That(allDamage.DamageDict.TryGetValue("Poison", out var poison) && poison > FixedPoint2.Zero,
                "The keg suicide should apply toxin (Poison) damage.");
            Assert.That(damageable.GetTotalDamage((victim, damageComp)), Is.GreaterThan(damageBefore),
                "The keg suicide should increase the victim's total damage.");
        });
    }

    /// <summary>
    /// The HONK variant wires the clown-name dataset, mirroring vg13's
    /// <c>selectedfirstname = "[pick(clown_names)]'s"</c> (<c>reagent_dispenser.dm:410-411</c>).
    /// </summary>
    [Test]
    public async Task HonkVariantUsesClownDataset()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BreweryBeerKeg");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BreweryKegComponent>(uid, out var keg), Is.True);

            var honk = keg!.Variants.FirstOrDefault(v => v.FirstNameFromDataset == "NamesClown");
            Assert.That(honk, Is.Not.Null, "The keg should carry a HONK variant wired to the NamesClown dataset.");
            Assert.That(honk!.FirstNameFromDatasetChance, Is.EqualTo(0.5f),
                "vg13 HONK bucket uses prob(50) for the clown first name.");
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

using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Dataset;
using Content.Shared.EntityConditions.Conditions.Body;
using Content.Shared.EntityEffects.Effects.Body;
using Content.Shared.EntityEffects.Effects.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Metabolism;
using Content.Shared.Nutrition.Components;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Enums;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// vg13 parity: the /vg/station13 Grey species. Confirms the species prototype,
/// MobGrey entity, and locale strings all load cleanly and that a freshly
/// spawned Grey has a populated humanoid body, grey blood, and the reduced
/// unarmed melee that mirrors vg13's frail grey (max_hurt_damage 3 vs the
/// human 5, species.dm:586).
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class GreySpeciesTest : GameTest
{
    private const string SpeciesId = "Grey";
    private const string MobProto = "MobGrey";
    private const string AppearanceProto = "AppearanceGrey";
    private const string MeatProto = "FoodMeatGrey";
    private const string GreyMetabolizerType = "Grey";
    private const string GreyHeartProto = "OrganGreyHeart";
    private const string AcidReagent = "SulfuricAcid";
    private const string AnimalMetabolizerType = "Animal";

    [Test]
    public async Task GreySpeciesPrototypeLoadsAndIsRoundStart()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<SpeciesPrototype>(SpeciesId, out var species), Is.True,
                "Grey species prototype should be registered.");

            Assert.That(species!.RoundStart, Is.True,
                "Grey should be selectable at character creation.");
            Assert.That(species.Prototype, Is.EqualTo(MobProto));
            Assert.That(species.DollPrototype, Is.EqualTo(AppearanceProto));

            // vg13 greys generate names probabilistically (`/datum/species/grey/makeName`,
            // species.dm:626): 90% alien (50/50 with surname) + 10% humanized.
            Assert.That(species.Naming, Is.EqualTo(SpeciesNaming.Grey),
                "Grey should use the probabilistic Grey naming mode, per vg13.");
        });
    }

    [Test]
    public async Task GreyLocaleStringResolves()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("species-name-grey");
            Assert.That(resolved, Is.Not.EqualTo("species-name-grey"),
                "species-name-grey should resolve to a localized string.");
            Assert.That(string.IsNullOrWhiteSpace(resolved), Is.False);
        });
    }

    [Test]
    public async Task GreyNameDatasetsHaveResolvableEntries()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();

            // Touch the first and last entry of each pool to catch typos in the prefix/count.
            foreach (var key in new[]
            {
                "names-grey-first-male-dataset-1",
                "names-grey-first-male-dataset-69",
                "names-grey-first-female-dataset-1",
                "names-grey-first-female-dataset-58",
                "names-grey-last-dataset-1",
                "names-grey-last-dataset-47",
            })
            {
                var resolved = loc.GetString(key);
                Assert.That(resolved, Is.Not.EqualTo(key),
                    $"Locale key {key} did not resolve — dataset prefix/count is out of sync with the ftl file.");
            }
        });
    }

    [Test]
    public async Task GreyHumanizedNameDatasetsHaveResolvableEntries()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();

            // Touch the first and last entry of each humanized pool (the 10% branch).
            foreach (var key in new[]
            {
                "names-grey-first-male-humanized-dataset-1",
                "names-grey-first-male-humanized-dataset-44",
                "names-grey-first-female-humanized-dataset-1",
                "names-grey-first-female-humanized-dataset-42",
                "names-grey-last-humanized-dataset-1",
                "names-grey-last-humanized-dataset-107",
            })
            {
                var resolved = loc.GetString(key);
                Assert.That(resolved, Is.Not.EqualTo(key),
                    $"Locale key {key} did not resolve — dataset prefix/count is out of sync with the ftl file.");
            }
        });
    }

    /// <summary>
    /// vg13 `/datum/species/grey/makeName` (species.dm:626) produces three name
    /// shapes, every one of which the SS14 port must be able to emit: an alien
    /// first name with no surname, an alien first+last, and a humanized first+last.
    /// The alien and humanized pools are disjoint, so the source pool of each
    /// generated token tells us which branch produced it.
    /// </summary>
    [Test]
    public async Task GreyNameGenerationCoversAllThreeShapes()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var naming = Server.System<NamingSystem>();
            var random = Server.ResolveDependency<IRobustRandom>();
            var proto = Server.ProtoMan;

            var alienFirst = Pool("NamesGreyFirstMale", proto)
                .Concat(Pool("NamesGreyFirstFemale", proto)).ToHashSet();
            var alienLast = Pool("NamesGreyLast", proto).ToHashSet();
            var humanizedFirst = Pool("NamesGreyFirstMaleHumanized", proto)
                .Concat(Pool("NamesGreyFirstFemaleHumanized", proto)).ToHashSet();
            var humanizedLast = Pool("NamesGreyLastHumanized", proto).ToHashSet();

            var sawAlienNoSurname = false;
            var sawAlienWithSurname = false;
            var sawHumanized = false;

            // Fixed seed so the run is deterministic, large sample so all three
            // branches (90% / split 50/50, 10%) are hit.
            random.SetSeed(8675309);

            for (var i = 0; i < 2000; i++)
            {
                var name = naming.GetName("Grey", Gender.Male);
                var tokens = name.Split(' ');

                if (tokens.Length == 1)
                {
                    Assert.That(alienFirst, Does.Contain(tokens[0]),
                        $"Single-token grey name '{name}' should be an alien first name.");
                    sawAlienNoSurname = true;
                }
                else if (tokens.Length == 2 && alienFirst.Contains(tokens[0]))
                {
                    Assert.That(alienLast, Does.Contain(tokens[1]),
                        $"Alien grey surname in '{name}' should come from the alien last pool.");
                    sawAlienWithSurname = true;
                }
                else if (tokens.Length == 2)
                {
                    Assert.That(humanizedFirst, Does.Contain(tokens[0]),
                        $"Humanized grey first name in '{name}' should come from the humanized pool.");
                    Assert.That(humanizedLast, Does.Contain(tokens[1]),
                        $"Humanized grey surname in '{name}' should come from the humanized pool.");
                    sawHumanized = true;
                }
                else
                {
                    Assert.Fail($"Unexpected grey name shape: '{name}'.");
                }
            }

            Assert.Multiple(() =>
            {
                Assert.That(sawAlienNoSurname, Is.True, "Never generated an alien name without a surname.");
                Assert.That(sawAlienWithSurname, Is.True, "Never generated an alien name with a surname.");
                Assert.That(sawHumanized, Is.True, "Never generated a humanized name.");
            });
        });
    }

    /// <summary>
    /// vg13's makeName splits alien (prob 90) vs humanized (10), and within the
    /// alien branch splits surname-present vs absent 50/50 (rand(0,1)). Assert the
    /// observed ratios over a large sample land in generous bounds around those
    /// probabilities (species.dm:626).
    /// </summary>
    [Test]
    public async Task GreyNameGenerationMatchesSourceProbabilities()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var naming = Server.System<NamingSystem>();
            var random = Server.ResolveDependency<IRobustRandom>();
            var proto = Server.ProtoMan;

            var humanizedFirst = Pool("NamesGreyFirstMaleHumanized", proto)
                .Concat(Pool("NamesGreyFirstFemaleHumanized", proto)).ToHashSet();

            const int samples = 10000;
            var humanized = 0;
            var alienWithSurname = 0;
            var alien = 0;

            random.SetSeed(12345);

            for (var i = 0; i < samples; i++)
            {
                var name = naming.GetName("Grey", Gender.Female);
                var tokens = name.Split(' ');
                var isHumanized = humanizedFirst.Contains(tokens[0]);

                if (isHumanized)
                {
                    humanized++;
                }
                else
                {
                    alien++;
                    if (tokens.Length == 2)
                        alienWithSurname++;
                }
            }

            var humanizedRatio = (double)humanized / samples;
            // 10% humanized (prob 90 alien else humanized) — generous bound for RNG.
            Assert.That(humanizedRatio, Is.InRange(0.07, 0.13),
                $"Humanized share {humanizedRatio:P1} should sit near the source's 10% (else branch).");

            var surnameRatio = (double)alienWithSurname / alien;
            // 50/50 surname on the alien branch (rand(0,1)).
            Assert.That(surnameRatio, Is.InRange(0.45, 0.55),
                $"Alien surname share {surnameRatio:P1} should sit near the source's 50% (rand(0,1)).");
        });
    }

    private static IReadOnlyList<string> Pool(string id, IPrototypeManager proto)
    {
        return proto.Index<LocalizedDatasetPrototype>(id).Values.Select(v => Loc.GetString(v)).ToList();
    }

    [Test]
    public async Task GreyMobSpawnsWithBodyAndOrgans()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "MobGrey should exist after spawn.");

            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "MobGrey should be a humanoid (AppearanceGrey parent).");
            Assert.That(SEntMan.HasComponent<BodyComponent>(uid), Is.True,
                "MobGrey should have a body component.");
            Assert.That(SEntMan.HasComponent<HandsComponent>(uid), Is.True,
                "MobGrey should have hands.");
            Assert.That(SEntMan.HasComponent<BloodstreamComponent>(uid), Is.True,
                "MobGrey should have a bloodstream (BaseSpeciesMobOrganic).");
        });
    }

    [Test]
    public async Task GreyHasReducedUnarmedMelee()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<MeleeWeaponComponent>(uid, out var melee), Is.True,
                "MobGrey should have an unarmed MeleeWeapon.");

            // vg13 grey max_hurt_damage is 3 vs the human 5 (species.dm:586). The
            // base species unarmed punch is Blunt 5; grey hands are capped to Blunt 3.
            Assert.That(melee!.Damage.DamageDict.TryGetValue("Blunt", out var blunt), Is.True,
                "MobGrey unarmed melee should define Blunt damage.");
            Assert.That(blunt, Is.EqualTo(FixedPoint2.New(3)),
                "MobGrey unarmed melee should deal Blunt 3 (vg13 max_hurt_damage 3).");
        });
    }

    [Test]
    public async Task GreyAppearanceDollSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True,
                "AppearanceGrey doll should spawn for chargen preview.");
            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "AppearanceGrey should be a humanoid (BaseSpeciesAppearance parent).");
        });
    }

    [Test]
    public async Task GreyBleedsGreyBlood()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodstreamComponent>(uid, out var blood), Is.True);

            // GreyBlood is the dedicated grey-pink (#CFAAAA) reagent, per vg13's
            // blood_color (species.dm:589); guards against regressing to red blood.
            Assert.That(blood!.BloodReferenceSolution.Contents.Any(r => r.Reagent.Prototype == "GreyBlood"),
                Is.True,
                "MobGrey bloodstream should be seeded with GreyBlood (grey-pink).");
        });
    }

    [Test]
    public async Task GreyButchersIntoGreyMeat()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            // vg13 `/datum/species/grey` sets meat_type to the grey meat snack
            // (species.dm:578); SS14 models species butcher meat via Butcherable,
            // mirroring MobHuman -> FoodMeatHuman.
            Assert.That(SEntMan.TryGetComponent<ButcherableComponent>(uid, out var butcherable), Is.True,
                "MobGrey should be butcherable.");
            Assert.That(butcherable!.SpawnedEntities.Any(e => e.PrototypeId == MeatProto), Is.True,
                "Butchering a Grey should yield FoodMeatGrey (vg13 grey meat_type).");
        });
    }

    [Test]
    public async Task GreyMetabolizerTypeExists()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            // vg13 greys carry the ACID4WATER anatomy flag (species.dm:592). SS14
            // models species-specific reagent metabolism with a metabolizer type;
            // the Grey type is what SulfuricAcid keys off so it skips its damage.
            Assert.That(Server.ProtoMan.HasIndex<MetabolizerTypePrototype>(GreyMetabolizerType), Is.True,
                "Grey metabolizer type prototype should be registered.");
        });
    }

    [Test]
    public async Task GreyHeartCarriesGreyMetabolizerType()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            // SulfuricAcid metabolizes in the Bloodstream stage, which is processed
            // by the heart. The grey heart must be tagged with the Grey metabolizer
            // type (alongside the inherited Animal type) so the acid effects can key
            // off it. This is what realizes ACID4WATER (species.dm:592) in SS14.
            Assert.That(Server.ProtoMan.TryIndex<EntityPrototype>(GreyHeartProto, out var heartProto), Is.True,
                "OrganGreyHeart prototype should exist.");
            Assert.That(heartProto!.TryGetComponent<MetabolizerComponent>(out var metabolizer, SEntMan.ComponentFactory),
                Is.True, "OrganGreyHeart should have a Metabolizer component.");
            Assert.That(metabolizer!.MetabolizerTypes, Is.Not.Null);
            Assert.That(metabolizer.MetabolizerTypes!.Contains(GreyMetabolizerType), Is.True,
                "OrganGreyHeart should be a Grey metabolizer (so acid hydrates instead of harming).");
            Assert.That(metabolizer.MetabolizerTypes.Contains(AnimalMetabolizerType), Is.True,
                "OrganGreyHeart should keep the inherited Animal metabolizer type.");
        });
    }

    [Test]
    public async Task SulfuricAcidIsHarmlessAndHydratingForGrey()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            // vg13: with ACID4WATER, sulphuric acid's on_mob_life damage is gated
            // behind dissolvable() == PACID, which returns WATER for greys, so the
            // acid does no damage (reagents_tools.dm:280-286, human_defense.dm:638).
            // The issue frames this as "hydrates instead of harming"; SS14 has a
            // thirst system, so greys also get SatiateThirst (mirroring water).
            Assert.That(Server.ProtoMan.TryIndex<ReagentPrototype>(AcidReagent, out var acid), Is.True,
                "SulfuricAcid reagent should exist.");
            Assert.That(acid!.Metabolisms, Is.Not.Null, "SulfuricAcid should have metabolisms.");
            Assert.That(acid.Metabolisms!.Metabolisms.TryGetValue("Bloodstream", out var bloodstream), Is.True,
                "SulfuricAcid should metabolize in the Bloodstream stage.");

            // The damage effect must be present and gated to NOT apply to greys.
            var healthChange = bloodstream!.Effects.OfType<HealthChange>().FirstOrDefault();
            Assert.That(healthChange, Is.Not.Null, "SulfuricAcid should still deal HealthChange damage.");
            var damageCondition = healthChange!.Conditions?.OfType<MetabolizerTypeCondition>().FirstOrDefault();
            Assert.That(damageCondition, Is.Not.Null,
                "SulfuricAcid damage should carry a MetabolizerTypeCondition.");
            Assert.That(damageCondition!.Type.Contains("Grey"), Is.True,
                "SulfuricAcid damage condition should reference the Grey metabolizer type.");
            Assert.That(damageCondition.Inverted, Is.True,
                "SulfuricAcid damage should be inverted (applies to everyone EXCEPT greys).");

            // Greys get a SatiateThirst effect gated TO the Grey type.
            var thirst = bloodstream.Effects.OfType<SatiateThirst>().FirstOrDefault();
            Assert.That(thirst, Is.Not.Null,
                "SulfuricAcid should hydrate greys (SatiateThirst), mirroring ACID4WATER water-swap.");
            var thirstCondition = thirst!.Conditions?.OfType<MetabolizerTypeCondition>().FirstOrDefault();
            Assert.That(thirstCondition, Is.Not.Null,
                "SulfuricAcid hydration should be gated by a MetabolizerTypeCondition.");
            Assert.That(thirstCondition!.Type.Contains("Grey"), Is.True,
                "SulfuricAcid hydration should reference the Grey metabolizer type.");
            Assert.That(thirstCondition.Inverted, Is.False,
                "SulfuricAcid hydration should apply ONLY to greys (not inverted).");
        });
    }

    [Test]
    public async Task GreyMeatExistsAndIsAcidic()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MeatProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "FoodMeatGrey should spawn.");

            // vg13 grey meat's New() adds SACID 3 (meat.dm:101); SACID -> SulfuricAcid.
            var solutionContainer = SEntMan.System<SharedSolutionContainerSystem>();
            Assert.That(solutionContainer.TryGetSolution(uid, "food", out _, out var solution), Is.True,
                "FoodMeatGrey should carry a 'food' solution.");
            Assert.That(solution!.Contents.Any(r => r.Reagent.Prototype == "SulfuricAcid"),
                Is.True,
                "FoodMeatGrey should contain SulfuricAcid (vg13 grey meat is slightly acidic).");
        });
    }
}

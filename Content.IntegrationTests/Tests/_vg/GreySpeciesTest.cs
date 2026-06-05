using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Nutrition.Components;
using Content.Shared.Weapons.Melee;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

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

            // vg13 greys can carry a surname (`/datum/species/grey/makeName`,
            // species.dm:626), so they use first + optional-last naming.
            Assert.That(species.Naming, Is.EqualTo(SpeciesNaming.FirstLast),
                "Grey names should support a surname slot, per vg13.");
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

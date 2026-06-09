using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// vg13 parity: the /vg/station13 Mushroom species
/// (code/modules/mob/living/carbon/species.dm:1158). Confirms the species
/// prototype, MobMushroom entity, and locale strings load cleanly and that a
/// freshly spawned mushroom person has a populated humanoid body, pale fungal
/// blood, and the source-true resistances (brute weakness, burn/tox resistance).
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class MushroomSpeciesTest : GameTest
{
    private const string SpeciesId = "Mushroom";
    private const string MobProto = "MobMushroom";
    private const string AppearanceProto = "AppearanceMushroom";

    [Test]
    public async Task MushroomSpeciesPrototypeLoadsAndIsRoundStart()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<SpeciesPrototype>(SpeciesId, out var species), Is.True,
                "Mushroom species prototype should be registered.");

            Assert.That(species!.RoundStart, Is.True,
                "Mushroom should be round-start selectable at character creation.");
            Assert.That(species.Prototype, Is.EqualTo(MobProto));
            Assert.That(species.DollPrototype, Is.EqualTo(AppearanceProto));

            // vg13 mushroom people get a genus + species-epithet name pair
            // (`/datum/species/mushroom/makeName`, species.dm:1221), so naming is
            // first + last. The species is gender NEUTER, so both first-name slots
            // share the single unisex genus pool.
            Assert.That(species.Naming, Is.EqualTo(SpeciesNaming.FirstLast),
                "Mushroom names should be first + last (genus + epithet), per vg13.");
            Assert.That(species.MaleFirstNames, Is.EqualTo(species.FemaleFirstNames),
                "Mushroom first names should be a single unisex genus pool shared by both slots.");
        });
    }

    [Test]
    public async Task MushroomLocaleStringResolves()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("species-name-mushroom");
            Assert.That(resolved, Is.Not.EqualTo("species-name-mushroom"),
                "species-name-mushroom should resolve to a localized string.");
            Assert.That(string.IsNullOrWhiteSpace(resolved), Is.False);
        });
    }

    [Test]
    public async Task MushroomNameDatasetsHaveResolvableEntries()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();

            // Touch the first and last entry of each pool to catch typos in the prefix/count.
            foreach (var key in new[]
            {
                "names-mushroom-first-dataset-1",
                "names-mushroom-first-dataset-54",
                "names-mushroom-last-dataset-1",
                "names-mushroom-last-dataset-97",
            })
            {
                var resolved = loc.GetString(key);
                Assert.That(resolved, Is.Not.EqualTo(key),
                    $"Locale key {key} did not resolve — dataset prefix/count is out of sync with the ftl file.");
            }
        });
    }

    [Test]
    public async Task MushroomMobSpawnsWithBodyAndOrgans()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "MobMushroom should exist after spawn.");

            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "MobMushroom should be a humanoid (AppearanceMushroom parent).");
            Assert.That(SEntMan.HasComponent<BodyComponent>(uid), Is.True,
                "MobMushroom should have a body component.");
            Assert.That(SEntMan.HasComponent<HandsComponent>(uid), Is.True,
                "MobMushroom should have hands.");
            Assert.That(SEntMan.HasComponent<BloodstreamComponent>(uid), Is.True,
                "MobMushroom should have a bloodstream (BaseSpeciesMobOrganic).");

            // vg13 resistances: brute_mod 1.8, burn_mod 0.6, tox_mod 0.8
            // (species.dm:1173-1175).
            Assert.That(SEntMan.TryGetComponent<DamageableComponent>(uid, out var damageable), Is.True,
                "MobMushroom should have a Damageable component.");
            Assert.That(damageable!.DamageModifierSetId, Is.EqualTo("Mushroom"),
                "MobMushroom should use the Mushroom damage modifier set (brute weak, burn/tox resist).");
        });
    }

    [Test]
    public async Task MushroomAppearanceDollSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True,
                "AppearanceMushroom doll should spawn for chargen preview.");
            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "AppearanceMushroom should be a humanoid (BaseSpeciesAppearance parent).");
        });
    }

    [Test]
    public async Task MushroomBleedsFungalSap()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodstreamComponent>(uid, out var blood), Is.True);

            // MushroomBlood is the dedicated pale fungal-sap (#D3D3D3) reagent, per
            // vg13's MUSHROOM_BLOOD (species.dm:1182); guards against regressing to
            // red blood.
            Assert.That(blood!.BloodReferenceSolution.Contents.Any(r => r.Reagent.Prototype == "MushroomBlood"),
                Is.True,
                "MobMushroom bloodstream should be seeded with MushroomBlood (pale grey).");
        });
    }
}

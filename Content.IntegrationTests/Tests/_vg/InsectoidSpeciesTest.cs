using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._vg.Speech.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Speech;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Issue #108 — port the /vg/station13 Insectoid species. Confirms the species
/// prototype, MobInsectoid entity, and locale strings all load cleanly and that
/// a freshly spawned Insectoid has a populated humanoid body with insect blood.
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class InsectoidSpeciesTest : GameTest
{
    private const string SpeciesId = "Insectoid";
    private const string MobProto = "MobInsectoid";
    private const string AppearanceProto = "AppearanceInsectoid";

    [Test]
    public async Task InsectoidSpeciesPrototypeLoadsAndIsRoundStart()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<SpeciesPrototype>(SpeciesId, out var species), Is.True,
                "Insectoid species prototype should be registered.");

            Assert.That(species!.RoundStart, Is.True,
                "Insectoid should be round-start selectable at character creation.");
            Assert.That(species.Prototype, Is.EqualTo(MobProto));
            Assert.That(species.DollPrototype, Is.EqualTo(AppearanceProto));

            // vg13 insectoids get a single unisex name with no surname
            // (`/datum/species/insectoid/makeName`): both first-name slots share
            // one pool and naming is first-only.
            Assert.That(species.Naming, Is.EqualTo(SpeciesNaming.First),
                "Insectoid names should be first-only (no surname), per vg13.");
            Assert.That(species.MaleFirstNames, Is.EqualTo(species.FemaleFirstNames),
                "Insectoid first names should be a single unisex pool shared by both slots.");
        });
    }

    [Test]
    public async Task InsectoidLocaleStringResolves()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("species-name-insectoid");
            Assert.That(resolved, Is.Not.EqualTo("species-name-insectoid"),
                "species-name-insectoid should resolve to a localized string.");
            Assert.That(string.IsNullOrWhiteSpace(resolved), Is.False);
        });
    }

    [Test]
    public async Task InsectoidNameDatasetsHaveResolvableEntries()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();

            // Touch the first and last entry of the unisex dataset to catch typos in the prefix/count.
            foreach (var key in new[]
            {
                "names-insectoid-dataset-1",
                "names-insectoid-dataset-30",
            })
            {
                var resolved = loc.GetString(key);
                Assert.That(resolved, Is.Not.EqualTo(key),
                    $"Locale key {key} did not resolve — dataset prefix/count is out of sync with the ftl file.");
            }
        });
    }

    [Test]
    public async Task InsectoidMobSpawnsWithBodyAndOrgans()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "MobInsectoid should exist after spawn.");

            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "MobInsectoid should be a humanoid (AppearanceInsectoid parent).");
            Assert.That(SEntMan.HasComponent<BodyComponent>(uid), Is.True,
                "MobInsectoid should have a body component.");
            Assert.That(SEntMan.HasComponent<HandsComponent>(uid), Is.True,
                "MobInsectoid should have hands.");
            Assert.That(SEntMan.HasComponent<BloodstreamComponent>(uid), Is.True,
                "MobInsectoid should have a bloodstream (BaseSpeciesMobOrganic).");
            Assert.That(SEntMan.HasComponent<InsectoidAccentComponent>(uid), Is.True,
                "MobInsectoid should carry the s->z speech accent (vg13 /datum/speech_filter/insectoid).");

            // vg13 resistances (tox_mod 0.5, rad_mod 0.5, burn_mod 1.1).
            Assert.That(SEntMan.TryGetComponent<DamageableComponent>(uid, out var damageable), Is.True,
                "MobInsectoid should have a Damageable component.");
            Assert.That(damageable!.DamageModifierSetId, Is.EqualTo("Insectoid"),
                "MobInsectoid should use the Insectoid damage modifier set (tox/rad resist, heat vuln).");

            // Dedicated chitter speech verb (vg13 Insectoid language).
            Assert.That(SEntMan.TryGetComponent<SpeechComponent>(uid, out var speech), Is.True,
                "MobInsectoid should have a Speech component.");
            Assert.That(speech!.SpeechVerb, Is.EqualTo("Insectoid"),
                "MobInsectoid should use the dedicated Insectoid speech verb.");
        });
    }

    [Test]
    public async Task InsectoidAppearanceDollSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True,
                "AppearanceInsectoid doll should spawn for chargen preview.");
            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "AppearanceInsectoid should be a humanoid (BaseSpeciesAppearance parent).");
        });
    }

    [Test]
    public async Task InsectoidInventoryTaggedWithSpeciesId()
    {
        // Worn clothing only resolves its Insectoid-fitted sprite when the wearer's
        // InventoryComponent is tagged with the species id (the same hook upstream
        // uses for Vox). Without this, equipped-<SLOT>-Insectoid RSI states and
        // <slot>-Insectoid clothingVisuals keys are never consulted.
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<InventoryComponent>(uid, out var inv), Is.True,
                "AppearanceInsectoid should have an Inventory component (InventoryBase parent).");
            Assert.That(inv!.SpeciesId, Is.EqualTo(SpeciesId),
                "Insectoid inventory must be tagged speciesId: Insectoid so worn clothing resolves its fitted sprite.");
        });
    }

    [Test]
    public async Task InsectoidBleedsInsectoidBlood()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodstreamComponent>(uid, out var blood), Is.True);

            // Defined inline in MobInsectoid; this guards against accidentally regressing to red blood.
            // InsectoidBlood is the dedicated white (#EBECE6) reagent, per vg13's INSECT_BLOOD.
            Assert.That(blood!.BloodReferenceSolution.Contents.Any(r => r.Reagent.Prototype == "InsectoidBlood"),
                Is.True,
                "MobInsectoid bloodstream should be seeded with InsectoidBlood (white).");
        });
    }
}

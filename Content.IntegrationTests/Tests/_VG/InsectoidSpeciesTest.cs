using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._VG.Speech.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._VG;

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

            // Touch the first and last entry of each dataset to catch typos in the prefix/count.
            foreach (var key in new[]
            {
                "names-insectoid-first-male-dataset-1",
                "names-insectoid-first-male-dataset-20",
                "names-insectoid-first-female-dataset-1",
                "names-insectoid-first-female-dataset-20",
                "names-insectoid-last-dataset-1",
                "names-insectoid-last-dataset-15",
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
    public async Task InsectoidBleedsInsectBlood()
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
            Assert.That(blood!.BloodReferenceSolution.Contents.Any(r => r.Reagent.Prototype == "InsectBlood"),
                Is.True,
                "MobInsectoid bloodstream should be seeded with InsectBlood.");
        });
    }
}

using Content.IntegrationTests.Fixtures;
using Content.Shared._vg.Species.Plasmaman;
using Content.Shared.Atmos.Components;
using Content.Shared.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Port of the /vg/station13 Plasmaman species. Confirms the species prototype,
/// MobPlasmaman entity, containment clothing, and locale strings all load
/// cleanly, and that a freshly spawned Plasmaman is a flammable humanoid
/// carrying the plasmaman ignite marker. Grounded in vg13
/// /datum/species/plasmaman
/// (code/modules/mob/living/carbon/human/species/plasmaman.dm:1).
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class PlasmamanSpeciesTest : GameTest
{
    private const string SpeciesId = "Plasmaman";
    private const string MobProto = "MobPlasmaman";
    private const string AppearanceProto = "AppearancePlasmaman";
    private const string SuitProto = "ClothingOuterSuitPlasmaman";
    private const string HelmetProto = "ClothingHeadHelmetPlasmaman";

    [Test]
    public async Task PlasmamanSpeciesPrototypeLoadsAndIsRoundStart()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<SpeciesPrototype>(SpeciesId, out var species), Is.True,
                "Plasmaman species prototype should be registered.");

            Assert.That(species!.RoundStart, Is.True,
                "Plasmaman should be round-start selectable at character creation.");
            Assert.That(species.Prototype, Is.EqualTo(MobProto));
            Assert.That(species.DollPrototype, Is.EqualTo(AppearanceProto));
        });
    }

    [Test]
    public async Task PlasmamanLocaleStringResolves()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("species-name-plasmaman");
            Assert.That(resolved, Is.Not.EqualTo("species-name-plasmaman"),
                "species-name-plasmaman should resolve to a localized string.");
            Assert.That(string.IsNullOrWhiteSpace(resolved), Is.False);
        });
    }

    [Test]
    public async Task PlasmamanMobSpawnsAsFlammableHumanoid()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "MobPlasmaman should exist after spawn.");

            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "MobPlasmaman should be a humanoid (AppearancePlasmaman parent).");
            Assert.That(SEntMan.HasComponent<BodyComponent>(uid), Is.True,
                "MobPlasmaman should have a body component.");
            Assert.That(SEntMan.HasComponent<HandsComponent>(uid), Is.True,
                "MobPlasmaman should have hands.");

            // Core trait: plasmamen are solid plasma and ignite in oxygen.
            Assert.That(SEntMan.HasComponent<PlasmamanComponent>(uid), Is.True,
                "MobPlasmaman should carry the Plasmaman ignite marker (vg13 /datum/species/plasmaman).");
            Assert.That(SEntMan.HasComponent<FlammableComponent>(uid), Is.True,
                "MobPlasmaman should be flammable (vg13 plasmamen burst into flame in oxygen).");

            // vg13 resistances (burn_mod 0.5, brute_mod 1.5).
            Assert.That(SEntMan.TryGetComponent<DamageableComponent>(uid, out var damageable), Is.True,
                "MobPlasmaman should have a Damageable component.");
            Assert.That(damageable!.DamageModifierSetId, Is.EqualTo("Plasmaman"),
                "MobPlasmaman should use the Plasmaman damage modifier set (heat resist, brute vuln).");
        });
    }

    [Test]
    public async Task PlasmamanAppearanceDollSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True,
                "AppearancePlasmaman doll should spawn for chargen preview.");
            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "AppearancePlasmaman should be a humanoid (BaseSpeciesAppearance parent).");
        });
    }

    [Test]
    public async Task PlasmamanContainmentClothingSeals()
    {
        EntityUid suit = default;
        EntityUid helmet = default;

        await Server.WaitPost(() =>
        {
            suit = SSpawn(SuitProto);
            helmet = SSpawn(HelmetProto);
        });

        await Server.WaitAssertion(() =>
        {
            // Both the suit and helmet must carry the containment marker — a
            // plasmaman only avoids igniting in oxygen while BOTH are worn
            // (vg13 handle_environment, plasmaman.dm:61).
            Assert.That(SEntMan.HasComponent<PlasmamanContainmentComponent>(suit), Is.True,
                "ClothingOuterSuitPlasmaman should carry PlasmamanContainment (CONTAINPLASMAMAN).");
            Assert.That(SEntMan.HasComponent<PlasmamanContainmentComponent>(helmet), Is.True,
                "ClothingHeadHelmetPlasmaman should carry PlasmamanContainment (CONTAINPLASMAMAN).");
        });
    }
}

using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Body.Components;
using Content.Shared.Body;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Markings;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Speech;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Port of the /vg/station13 Skrell amphibian species. Confirms the species
/// prototype, MobSkrell entity, tentacle-hair markings, and locale strings load
/// cleanly, that a spawned Skrell has a populated humanoid body, and that it
/// breathes oxygen like vg13's <c>/datum/species/skrell</c> (no breath_type
/// override, code/modules/mob/living/carbon/species.dm:702).
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class SkrellSpeciesTest : GameTest
{
    private const string SpeciesId = "Skrell";
    private const string MobProto = "MobSkrell";
    private const string AppearanceProto = "AppearanceSkrell";

    [Test]
    public async Task SkrellSpeciesPrototypeLoadsAndIsRoundStart()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<SpeciesPrototype>(SpeciesId, out var species), Is.True,
                "Skrell species prototype should be registered.");

            Assert.That(species!.RoundStart, Is.True,
                "Skrell should be round-start selectable at character creation.");
            Assert.That(species.Prototype, Is.EqualTo(MobProto));
            Assert.That(species.DollPrototype, Is.EqualTo(AppearanceProto));
        });
    }

    [Test]
    public async Task SkrellLocaleStringResolves()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("species-name-skrell");
            Assert.That(resolved, Is.Not.EqualTo("species-name-skrell"),
                "species-name-skrell should resolve to a localized string.");
            Assert.That(string.IsNullOrWhiteSpace(resolved), Is.False);
        });
    }

    [Test]
    public async Task SkrellTentacleHairMarkingsLoad()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            // vg13 ships six gender-gated tentacle "hair" styles for Skrell
            // (code/modules/mob/new_player/sprite_accessories.dm:837-878).
            foreach (var id in new[]
            {
                "SkrellTentaclesMale",
                "SkrellTentaclesFemale",
                "SkrellTentaclesGoldMale",
                "SkrellTentaclesGoldFemale",
                "SkrellTentaclesClothMale",
                "SkrellTentaclesClothFemale",
            })
            {
                Assert.That(Server.ProtoMan.TryIndex<MarkingPrototype>(id, out var marking), Is.True,
                    $"Skrell tentacle marking {id} should be registered.");
                Assert.That(marking!.BodyPart, Is.EqualTo(HumanoidVisualLayers.Hair),
                    $"{id} should be a Hair-layer marking.");
                Assert.That(marking.GroupWhitelist, Is.Not.Null);
                Assert.That(marking.GroupWhitelist!.Select(g => g.Id), Does.Contain(SpeciesId),
                    $"{id} should be whitelisted to the Skrell markings group.");
            }
        });
    }

    [Test]
    public async Task SkrellMobSpawnsWithBodyAndBreathesOxygen()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "MobSkrell should exist after spawn.");

            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "MobSkrell should be a humanoid (AppearanceSkrell parent).");
            Assert.That(SEntMan.HasComponent<BodyComponent>(uid), Is.True,
                "MobSkrell should have a body component.");
            Assert.That(SEntMan.HasComponent<HandsComponent>(uid), Is.True,
                "MobSkrell should have hands.");

            // vg13 Skrell define no breath_type, so they inherit the species
            // default oxygen breathing (BaseSpeciesMobOrganic's standard
            // Respirator), exactly like humans.
            Assert.That(SEntMan.HasComponent<RespiratorComponent>(uid), Is.True,
                "MobSkrell should breathe via the standard Respirator (oxygen).");

            Assert.That(SEntMan.TryGetComponent<SpeechComponent>(uid, out var speech), Is.True,
                "MobSkrell should have a Speech component.");
            Assert.That(speech!.SpeechVerb, Is.EqualTo("Skrell"),
                "MobSkrell should use the dedicated Skrell (warbling) speech verb.");
        });
    }

    [Test]
    public async Task SkrellAppearanceDollSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True,
                "AppearanceSkrell doll should spawn for chargen preview.");
            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "AppearanceSkrell should be a humanoid (BaseSpeciesAppearance parent).");
        });
    }
}

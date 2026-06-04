using Content.IntegrationTests.Fixtures;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// vg13 parity: the /vg/station13 Frankenstein.
///
/// Grounding note: vg13 Frankenstein is NOT a /datum/species. It is the
/// /mob/living/carbon/human/frankenstein mob
/// (code/modules/mob/living/carbon/human/human.dm:107) which picks a random base
/// species and a random species per external organ, with no own sprite and no
/// damage/resistance modifiers. It is never offered in character creation — only
/// admins/events spawn it (Rambler Frankensteinize, change projectile, dynamic
/// midround ruleset, meteor, trader crate). This port reuses the human
/// appearance/body (the species' fallback and a member of the vg13 random pool)
/// and is gated out of chargen with RoundStart=false, the closest SS14 analog to
/// vg13's actual reachability. The wiki-flavored "reduced blunt / extra burn
/// damage", "admin toggle", and "mismatched limb-color" descriptions have no vg13
/// source and are intentionally NOT implemented as parity (see PR DIVERGENCES).
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class FrankensteinSpeciesTest : GameTest
{
    private const string SpeciesId = "Frankenstein";
    private const string MobProto = "MobFrankenstein";
    private const string AppearanceProto = "AppearanceFrankenstein";

    [Test]
    public async Task FrankensteinSpeciesPrototypeLoadsAndIsNotRoundStart()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<SpeciesPrototype>(SpeciesId, out var species), Is.True,
                "Frankenstein species prototype should be registered.");

            // vg13 never lists Frankenstein in character creation; it is admin/event
            // spawned only. RoundStart=false keeps it out of chargen while leaving
            // it spawnable, mirroring vg13's reachability.
            Assert.That(species!.RoundStart, Is.False,
                "Frankenstein must NOT be round-start selectable: vg13 only admin/event spawns it.");
            Assert.That(species.Prototype, Is.EqualTo(MobProto));
            Assert.That(species.DollPrototype, Is.EqualTo(AppearanceProto));
        });
    }

    [Test]
    public async Task FrankensteinLocaleStringResolves()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("species-name-frankenstein");
            Assert.That(resolved, Is.Not.EqualTo("species-name-frankenstein"),
                "species-name-frankenstein should resolve to a localized string.");
            Assert.That(string.IsNullOrWhiteSpace(resolved), Is.False);
        });
    }

    [Test]
    public async Task FrankensteinMobSpawnsWithBody()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "MobFrankenstein should exist after spawn.");

            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "MobFrankenstein should be a humanoid (AppearanceFrankenstein parent).");
            Assert.That(SEntMan.HasComponent<BodyComponent>(uid), Is.True,
                "MobFrankenstein should have a body component.");
            Assert.That(SEntMan.HasComponent<HandsComponent>(uid), Is.True,
                "MobFrankenstein should have hands.");
            Assert.That(SEntMan.HasComponent<BloodstreamComponent>(uid), Is.True,
                "MobFrankenstein should have a bloodstream (BaseSpeciesMobOrganic).");
        });
    }

    [Test]
    public async Task FrankensteinAppearanceDollSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True,
                "AppearanceFrankenstein doll should spawn for the species preview.");
            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "AppearanceFrankenstein should be a humanoid (BaseSpeciesAppearance parent).");
        });
    }
}

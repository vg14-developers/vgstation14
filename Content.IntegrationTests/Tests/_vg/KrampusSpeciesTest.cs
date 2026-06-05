using Content.IntegrationTests.Fixtures;
using Content.Shared.Body;
using Content.Shared.Damage.Components;
using Content.Shared.Flash.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Port of the /vg/station13 Krampus species. Confirms the species prototype,
/// MobKrampus entity and locale strings load cleanly, that Krampus is an
/// event/admin mob (not round-start), and that a spawned Krampus is built with
/// the invulnerability and flash immunity its vg13 source defines.
/// </summary>
[TestFixture]
[TestOf(typeof(SpeciesPrototype))]
public sealed class KrampusSpeciesTest : GameTest
{
    private const string SpeciesId = "Krampus";
    private const string MobProto = "MobKrampus";
    private const string AppearanceProto = "AppearanceKrampus";

    [Test]
    public async Task KrampusSpeciesPrototypeLoadsAndIsNotRoundStart()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<SpeciesPrototype>(SpeciesId, out var species), Is.True,
                "Krampus species prototype should be registered.");

            // vg13 Krampus is an event/admin mob with no chargen path, so it must
            // not be round-start selectable in character creation.
            Assert.That(species!.RoundStart, Is.False,
                "Krampus should not be round-start selectable (event/admin mob).");
            Assert.That(species.Prototype, Is.EqualTo(MobProto));
            Assert.That(species.DollPrototype, Is.EqualTo(AppearanceProto));

            // vg13 /mob/living/carbon/human/krampus has a fixed real_name "Krampus":
            // first-only naming over a single-entry pool always yields "Krampus".
            Assert.That(species.Naming, Is.EqualTo(SpeciesNaming.First),
                "Krampus names should be first-only (fixed name), per vg13.");
            Assert.That(species.MaleFirstNames, Is.EqualTo(species.FemaleFirstNames),
                "Krampus first names should be a single shared pool.");
        });
    }

    [Test]
    public async Task KrampusLocaleStringResolves()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("species-name-krampus");
            Assert.That(resolved, Is.Not.EqualTo("species-name-krampus"),
                "species-name-krampus should resolve to a localized string.");
            Assert.That(string.IsNullOrWhiteSpace(resolved), Is.False);
        });
    }

    [Test]
    public async Task KrampusNameDatasetResolvesToKrampus()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var resolved = loc.GetString("names-krampus-dataset-1");
            Assert.That(resolved, Is.EqualTo("Krampus"),
                "Krampus name dataset should resolve to the fixed name \"Krampus\".");
        });
    }

    [Test]
    public async Task KrampusMobSpawnsWithBodyAndInvulnerability()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "MobKrampus should exist after spawn.");

            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "MobKrampus should be a humanoid (AppearanceKrampus parent).");
            Assert.That(SEntMan.HasComponent<BodyComponent>(uid), Is.True,
                "MobKrampus should have a body component.");
            Assert.That(SEntMan.HasComponent<HandsComponent>(uid), Is.True,
                "MobKrampus should have hands.");

            // vg13 status_flags = GODMODE and the Stun/Knockdown/Paralyse no-ops map
            // to GodmodeComponent (cancels damage and bad status effects).
            Assert.That(SEntMan.HasComponent<GodmodeComponent>(uid), Is.True,
                "MobKrampus should be invulnerable (vg13 GODMODE).");

            // vg13 eyecheck() returns 2 (immune to flashes).
            Assert.That(SEntMan.HasComponent<FlashImmunityComponent>(uid), Is.True,
                "MobKrampus should be immune to flashes (vg13 eyecheck).");

            // vg13 cold_level_1 = 50, heat_level_1 = 2000 (Kelvin air-temp thresholds).
            Assert.That(SEntMan.TryGetComponent<TemperatureDamageComponent>(uid, out var temp), Is.True,
                "MobKrampus should have a TemperatureDamage component.");
            Assert.That(temp!.ColdDamageThreshold, Is.EqualTo(50f),
                "Krampus cold damage threshold should be vg13 cold_level_1 = 50 K.");
            Assert.That(temp.HeatDamageThreshold, Is.EqualTo(2000f),
                "Krampus heat damage threshold should be vg13 heat_level_1 = 2000 K.");
        });
    }

    [Test]
    public async Task KrampusAppearanceDollSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(AppearanceProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True,
                "AppearanceKrampus doll should spawn for chargen preview.");
            Assert.That(SEntMan.HasComponent<HumanoidProfileComponent>(uid), Is.True,
                "AppearanceKrampus should be a humanoid (BaseSpeciesAppearance parent).");
        });
    }
}

using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
using Content.Shared._vg.Body;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Containers;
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
/// species and then gives each external organ its own random species' sprite — a
/// patchwork amalgamation — with no own sprite and no damage/resistance modifiers.
/// It is never offered in character creation — only admins/events spawn it (Rambler
/// Frankensteinize, change projectile, dynamic midround ruleset, meteor, trader
/// crate). This port reproduces the amalgamation with a FrankensteinComponent that
/// re-rolls each external organ to a random donor species at spawn (the base
/// appearance stays human, vg13's fallback) and is gated out of chargen with
/// RoundStart=false, the closest SS14 analog to vg13's reachability. The random
/// *base* species and random tail are noted divergences; the wiki-flavored "reduced
/// blunt / extra burn damage" and "admin toggle" descriptions have no vg13 source
/// and are intentionally NOT implemented as parity (see PR DIVERGENCES).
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

    [Test]
    public async Task FrankensteinMobCarriesOrganRandomizer()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            Assert.That(Server.ProtoMan.TryIndex<EntityPrototype>(MobProto, out var proto), Is.True,
                "MobFrankenstein prototype should be registered.");
            Assert.That(proto!.TryGetComponent<FrankensteinComponent>(out var frank, SEntMan.ComponentFactory), Is.True,
                "MobFrankenstein must carry the Frankenstein organ-randomizer component.");
            Assert.That(frank!.SpeciesPool, Is.Not.Empty,
                "Frankenstein needs a donor species pool to build a patchwork from.");
            Assert.That(frank.Categories, Is.Not.Empty,
                "Frankenstein needs external organ categories to randomize.");
        });
    }

    [Test]
    public async Task FrankensteinExternalOrgansAreAPatchwork()
    {
        // vg13 gives each external organ a random species' sprite. Spawn several
        // Frankensteins and confirm the torso organ (one fixed external slot) is drawn
        // from more than one species' organ entity. With a multi-species pool, seeing a
        // single torso across 8 spawns is astronomically unlikely, so this is not flaky.
        // Organs are read via the container system so the test needs no privileged
        // access to the body/organ components.
        var torsoOrgans = new HashSet<string>();

        await Server.WaitAssertion(() =>
        {
            var containers = SEntMan.System<SharedContainerSystem>();

            for (var i = 0; i < 8; i++)
            {
                var mob = SSpawn(MobProto);

                Assert.That(containers.TryGetContainer(mob, BodyComponent.ContainerID, out var organs), Is.True,
                    "Body organ container should exist after map-init.");

                foreach (var organ in organs!.ContainedEntities)
                {
                    if (!SEntMan.TryGetComponent<OrganComponent>(organ, out var organComp))
                        continue;
                    if (organComp.Category is not { } category || category.Id != "Torso")
                        continue;

                    var protoId = SEntMan.GetComponent<MetaDataComponent>(organ).EntityPrototype?.ID;
                    if (protoId != null)
                        torsoOrgans.Add(protoId);
                }

                SEntMan.DeleteEntity(mob);
            }

            Assert.That(torsoOrgans, Has.Count.GreaterThanOrEqualTo(2),
                "Frankenstein torso should be randomized across donor species, but only saw: "
                + string.Join(", ", torsoOrgans));
        });
    }
}

using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Body.Systems;
using Content.Server.Station.Systems;
using Content.Shared._vg.Species.Plasmaman;
using Content.Shared.Atmos.Components;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage.Components;
using Content.Shared.Hands.Components;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Content.Server.Speech.Components;
using Content.Shared.Inventory;
using Content.Shared.Nutrition.Components;
using Content.Shared.Preferences;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Port of the /vg/station13 Plasmaman species. Confirms the species prototype,
/// MobPlasmaman entity, containment clothing, butcher meat, accent, no-blood
/// anatomy, heat thresholds, and the playability-critical roundstart sealed gear
/// all load and behave correctly. Grounded in vg13 /datum/species/plasmaman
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
    private const string MeatProto = "FoodMeatPlasmaman";
    // Food edibles hold their reagents in a solution named "food"
    // (EdibleComponent.Solution default). vg13 plasmaman meat is mostly plasma.
    private const string FoodSolutionName = "food";
    private const string PlasmaReagent = "Plasma";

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

    [Test]
    public async Task PlasmamanHasAccentAndButcherMeat()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            // vg13 plasmamen speak with the unathi/lizard hiss filter
            // (plasmaman.dm:42-44). SS14 reuses the reptilian LizardAccent.
            Assert.That(SEntMan.HasComponent<LizardAccentComponent>(uid), Is.True,
                "MobPlasmaman should hiss like a lizard (vg13 unathi speech filter).");

            // vg13 meat_type = .../meat/plasmaman (plasmaman.dm:38): butchering a
            // plasmaman yields plasmaman meat, not normal meat.
            Assert.That(SEntMan.TryGetComponent<ButcherableComponent>(uid, out var butcherable), Is.True,
                "MobPlasmaman should be butcherable.");
            Assert.That(butcherable!.SpawnedEntities.Any(e => e.PrototypeId == MeatProto), Is.True,
                "Butchering a plasmaman should drop plasmaman meat (vg13 meat_type).");
        });
    }

    [Test]
    public async Task PlasmamanMeatSpawns()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MeatProto);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "Plasmaman meat should spawn.");

            // vg13 plasmaman meat carries 5u PLASMA (meat.dm:487) — eating it
            // feeds a plasmaman and poisons everyone else.
            var solutions = Server.System<SharedSolutionContainerSystem>();
            Assert.That(solutions.TryGetSolution(uid, FoodSolutionName, out _, out var solution), Is.True,
                "Plasmaman meat should have a food solution.");
            Assert.That(solution!.ContainsPrototype(PlasmaReagent), Is.True,
                "Plasmaman meat's food solution should contain plasma (vg13 meat.dm:487).");
        });
    }

    [Test]
    public async Task PlasmamanDoesNotBleedAndHasPlasmaBlood()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            // vg13 anatomy_flags = NO_BLOOD (plasmaman.dm:9): plasmamen never
            // bleed. We keep a bloodstream (for plasma metabolism) but zero the
            // bleed and color the blood plasma-purple (plasmaman.dm:10).
            Assert.That(SEntMan.TryGetComponent<BloodstreamComponent>(uid, out var blood), Is.True,
                "MobPlasmaman should have a bloodstream for plasma metabolism.");
            Assert.That(blood!.MaxBleedAmount, Is.EqualTo(0f),
                "Plasmamen do not bleed (vg13 NO_BLOOD).");
            Assert.That(blood.BloodReferenceSolution.Contents.Any(r => r.Reagent.Prototype == "PlasmamanBlood"), Is.True,
                "Plasmaman blood should be the plasma-purple PlasmamanBlood reagent.");
        });
    }

    [Test]
    public async Task PlasmamanHasHighHeatThreshold()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn(MobProto);
        });

        await Server.WaitAssertion(() =>
        {
            // vg13 heat_level_1 = 350 K (plasmaman.dm:33, already Kelvin) — far
            // above the 325 K base. Plasmamen shrug off heat that burns humans.
            Assert.That(SEntMan.TryGetComponent<TemperatureDamageComponent>(uid, out var temp), Is.True,
                "MobPlasmaman should have temperature-damage thresholds.");
            Assert.That(temp!.HeatDamageThreshold, Is.EqualTo(350f),
                "Plasmaman heat damage should begin at 350 K (vg13 heat_level_1).");
        });
    }

    /// <summary>
    /// Playability-critical: a freshly-spawned roundstart plasmaman with NO
    /// chosen loadout must still come out SEALED (containment suit + helmet) and
    /// carrying a plasma tank, so it does not instantly ignite in the station's
    /// oxygen and can actually breathe. Mirrors vg13 final_equip (plasmaman.dm:47-53).
    /// </summary>
    [Test]
    public async Task PlasmamanRoundStartSpawnsSealedWithPlasmaTank()
    {
        var stationSpawning = Server.System<StationSpawningSystem>();
        var internals = Server.System<InternalsSystem>();
        var inventory = Server.System<InventorySystem>();

        var testMap = await Pair.CreateTestMap();

        await Server.WaitAssertion(() =>
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(SpeciesId);
            var mob = stationSpawning.SpawnPlayerMob(testMap.GridCoords, "TestPlasmamanRoundStart", profile, station: null);

            Assert.That(SEntMan.HasComponent<PlasmamanComponent>(mob), Is.True,
                "Spawned mob should be a plasmaman.");

            // Sealed: both containment slots filled by PlasmamanSpawnGearSystem.
            Assert.That(inventory.TryGetSlotEntity(mob, "outerClothing", out var suit), Is.True,
                "Roundstart plasmaman should be wearing an outer suit.");
            Assert.That(SEntMan.HasComponent<PlasmamanContainmentComponent>(suit!.Value), Is.True,
                "The outer suit must be a containment suit so the plasmaman stays sealed.");

            Assert.That(inventory.TryGetSlotEntity(mob, "head", out var head), Is.True,
                "Roundstart plasmaman should be wearing a helmet.");
            Assert.That(SEntMan.HasComponent<PlasmamanContainmentComponent>(head!.Value), Is.True,
                "The helmet must be a containment helmet so the plasmaman stays sealed.");

            // Plasma tank in suit storage — the breathing supply.
            Assert.That(inventory.TryGetSlotEntity(mob, "suitstorage", out var tank), Is.True,
                "Roundstart plasmaman should have a tank in suit storage.");
            Assert.That(SEntMan.HasComponent<GasTankComponent>(tank!.Value), Is.True,
                "The suit-storage item should be a gas tank.");

            // Internals auto-engaged on the plasma tank — they breathe plasma.
            Assert.That(internals.AreInternalsWorking(mob), Is.True,
                "A sealed plasmaman should have internals running on its plasma tank.");

            SEntMan.DeleteEntity(mob);
        });
    }

    [TestPrototypes]
    private const string Prototypes = @"
- type: playTimeTracker
  id: PlayTimePlasmamanRoundStart

# A bare job with NO starting gear — the species pre-equip must do all the work.
- type: job
  id: TestPlasmamanRoundStart
  playTimeTracker: PlayTimePlasmamanRoundStart
";
}

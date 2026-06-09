#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.Components;
using Content.Server.Construction.Components;
using Content.Shared.Access.Components;
using Content.Shared.Construction.Components;
using Content.Shared.SmartFridge;
using Content.Shared.Whitelist;
using Robust.Shared.GameObjects;
using Robust.Shared.Physics;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the refrigerated blood bank.
/// Ports vg13 /obj/machinery/smartfridge/bloodbank: a wall-sized SmartFridge that
/// is dense, opaque and airtight, takes only blood packs, and grants any crew
/// access (the vg13 subtype sets no req_access).
/// </summary>
[TestFixture]
[TestOf(typeof(SmartFridgeComponent))]
public sealed class BloodBankTest : GameTest
{
    private const string BloodBank = "SmartFridgeBlood";
    private const string BloodBankFilled = "SmartFridgeBloodFilled";
    private const string BloodBankBoardRecipe = "BloodBankCircuitboard";

    [Test]
    public async Task BloodBankBlocksVisionMovementAndAir()
    {
        EntityUid uid = default;

        await Server.WaitPost(() => uid = SSpawn(BloodBank));

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "Blood bank should spawn.");

            // vg13 opacity=1 (smartfridge.dm:9): blocks vision.
            Assert.That(SEntMan.HasComponent<OccluderComponent>(uid), Is.True,
                "Blood bank must occlude vision like the vg13 opaque smartfridge.");

            // vg13 update_nearby_tiles (smartfridge.dm:128): blocks air.
            Assert.That(SEntMan.HasComponent<AirtightComponent>(uid), Is.True,
                "Blood bank must be airtight like the vg13 smartfridge.");

            // vg13 density=1 (smartfridge.dm:8): blocks movement via a dense static fixture.
            Assert.That(SEntMan.TryGetComponent<FixturesComponent>(uid, out var fixtures), Is.True,
                "Blood bank must have collision fixtures so it blocks movement.");
            Assert.That(fixtures!.Fixtures.Values.Any(f => f.Hard && f.Density > 0f), Is.True,
                "Blood bank must have a hard, dense fixture to block movement.");
        });
    }

    [Test]
    public async Task BloodBankAcceptsOnlyBloodPacks()
    {
        EntityUid bank = default;
        EntityUid pack = default;
        EntityUid notPack = default;

        await Server.WaitPost(() =>
        {
            bank = SSpawn(BloodBank);
            pack = SSpawn("BloodPack");
            notPack = SSpawn("Beaker");
        });

        await Server.WaitAssertion(() =>
        {
            var fridge = SEntMan.GetComponent<SmartFridgeComponent>(bank);
            Assert.That(fridge.Whitelist, Is.Not.Null,
                "Blood bank must whitelist what it accepts.");

            var whitelist = SEntMan.System<EntityWhitelistSystem>();
            Assert.That(whitelist.IsValid(fridge.Whitelist!, pack), Is.True,
                "A blood pack must pass the blood bank whitelist.");
            Assert.That(whitelist.IsValid(fridge.Whitelist!, notPack), Is.False,
                "Non-blood-pack items must be refused (vg13 accepts only reagent_containers/blood).");
        });
    }

    [Test]
    public async Task BloodBankGrantsAccessToAnyCrew()
    {
        EntityUid uid = default;

        await Server.WaitPost(() => uid = SSpawn(BloodBank));

        await Server.WaitAssertion(() =>
        {
            // vg13 bloodbank sets no req_access, so the access reader has no required
            // access groups and lets any crew deposit and withdraw.
            Assert.That(SEntMan.TryGetComponent<AccessReaderComponent>(uid, out var reader), Is.True,
                "Blood bank should carry an access reader inherited from SmartFridge.");
            Assert.That(reader!.AccessLists, Is.Empty,
                "Blood bank must require no access (vg13 bloodbank has no req_access).");
        });
    }

    [Test]
    public async Task BloodBankBoardBuildsTheBloodBank()
    {
        await Server.WaitAssertion(() =>
        {
            var compFact = SEntMan.ComponentFactory;

            Assert.That(SProtoMan.TryIndex<EntityPrototype>(BloodBankBoardRecipe, out var board), Is.True,
                "The blood bank machine board prototype should exist.");
            Assert.That(board!.TryGetComponent<MachineBoardComponent>(out var mbc, compFact), Is.True,
                "The blood bank board should carry a MachineBoard component.");
            Assert.That(mbc!.Prototype, Is.EqualTo(BloodBank),
                "The blood bank board must build the blood bank machine.");

            Assert.That(SProtoMan.TryIndex<EntityPrototype>(BloodBank, out var machine), Is.True);
            Assert.That(machine!.TryGetComponent<MachineComponent>(out var mc, compFact), Is.True,
                "The blood bank must be a constructable machine.");
            Assert.That(mc!.Board, Is.EqualTo(BloodBankBoardRecipe),
                "The blood bank's board must round-trip to its own circuitboard.");
        });
    }

    [Test]
    public async Task BloodBankFilledPreStocksBloodPacks()
    {
        EntityUid uid = default;

        await Server.WaitPost(() => uid = SSpawn(BloodBankFilled));

        await Server.WaitAssertion(() =>
        {
            // The filled mapping variant pre-loads packs into the smart-fridge inventory,
            // which the SmartFridge surfaces as UI entries (vg13 bloodbank/filled, smartfridge.dm:328).
            var fridge = SEntMan.GetComponent<SmartFridgeComponent>(uid);
            Assert.That(fridge.Entries, Is.Not.Empty,
                "A filled blood bank should expose its pre-stocked packs in the UI.");

            var totalStocked = fridge.ContainedEntries.Values.Sum(set => set.Count);
            Assert.That(totalStocked, Is.GreaterThan(0),
                "A filled blood bank should actually contain blood packs.");
        });
    }
}

using Content.IntegrationTests.Fixtures;
using Content.Shared.Kitchen;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// vg13 parity: butchering a named mob names the resulting meat after the
/// victim, mirroring the base-meat <c>New(M)</c> in
/// code/modules/reagents/reagent_containers/food/snacks/meat.dm:15-22 — meat
/// becomes "[M.name] [meatword]" (e.g. "Urist meat"), the rename is skipped for
/// "UNKNOWN" victims, and only meat products are renamed. vg13_sha
/// 8f05182163946c4133aa829e5e4ea96c1abc3d37.
/// </summary>
[TestFixture]
[TestOf(typeof(SharedKitchenSpikeSystem))]
public sealed class ButcheredMeatNameTest : GameTest
{
    // Generic raw animal meat (FoodMeatRawBase) — carries the Meat tag.
    private const string MeatProto = "FoodMeat";

    // A non-meat butcher product (e.g. lavaland watcher drops DiamondOre1) — has
    // no Meat tag, so it must keep its own name.
    private const string NonMeatProto = "DiamondOre1";

    private const string VictimName = "Urist McHands";

    [Test]
    public async Task NamedVictimMeatTakesVictimName()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var spike = SEntMan.System<SharedKitchenSpikeSystem>();
            var meta = SEntMan.System<MetaDataSystem>();

            var victim = SSpawn("MobHuman");
            meta.SetEntityName(victim, VictimName);

            var meat = SSpawn(MeatProto);
            spike.NameButcherProduct(meat, victim);

            // vg13 "[M.name] [meatword]" with meatword = "meat" (meat.dm:9,18).
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(meat).EntityName,
                Is.EqualTo($"{VictimName} meat"),
                "Meat butchered from a named mob should be named '[victim] meat'.");
        });
    }

    [Test]
    public async Task UnknownVictimMeatKeepsDefaultName()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var spike = SEntMan.System<SharedKitchenSpikeSystem>();
            var meta = SEntMan.System<MetaDataSystem>();

            var victim = SSpawn("MobHuman");
            // vg13 skips the rename when uppertext(M.name) == "UNKNOWN" (meat.dm:19);
            // the comparison is case-insensitive, so "Unknown" must also fall back.
            meta.SetEntityName(victim, "Unknown");

            var meat = SSpawn(MeatProto);
            var defaultName = SEntMan.GetComponent<MetaDataComponent>(meat).EntityName;

            spike.NameButcherProduct(meat, victim);

            Assert.That(SEntMan.GetComponent<MetaDataComponent>(meat).EntityName,
                Is.EqualTo(defaultName),
                "Meat from an UNKNOWN victim should keep its default species name.");
        });
    }

    [Test]
    public async Task NonMeatProductIsNotRenamed()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var spike = SEntMan.System<SharedKitchenSpikeSystem>();
            var meta = SEntMan.System<MetaDataSystem>();

            var victim = SSpawn("MobHuman");
            meta.SetEntityName(victim, VictimName);

            var ore = SSpawn(NonMeatProto);
            var defaultName = SEntMan.GetComponent<MetaDataComponent>(ore).EntityName;

            spike.NameButcherProduct(ore, victim);

            // vg13 only renames /meat objects; a non-meat butcher drop keeps its
            // own name rather than becoming "[victim] meat".
            Assert.That(SEntMan.GetComponent<MetaDataComponent>(ore).EntityName,
                Is.EqualTo(defaultName),
                "Non-meat butcher products should not be renamed after the victim.");
        });
    }

    [Test]
    public async Task MeatNameLocaleStringResolvesToVictimMeat()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var loc = Server.ResolveDependency<ILocalizationManager>();
            var victim = SSpawn("MobHuman");
            SEntMan.System<MetaDataSystem>().SetEntityName(victim, VictimName);

            var resolved = loc.GetString("comp-kitchen-spike-meat-name", ("victim", victim));
            Assert.That(resolved, Is.EqualTo($"{VictimName} meat"),
                "comp-kitchen-spike-meat-name should render '[victim] meat' (vg13 format).");
        });
    }
}

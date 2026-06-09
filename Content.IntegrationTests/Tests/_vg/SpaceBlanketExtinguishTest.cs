using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._vg.Clothing.Components;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Ports vg13's space-blanket self-extinguish behaviour
/// (extinguishingProb = 70, code/modules/clothing/suits/miscellaneous.dm:899,
/// vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37). A worn space blanket
/// carries <see cref="WornExtinguishComponent"/> with Probability 0.70, and the
/// worn-extinguish system extinguishes an on-fire wearer when the per-fire-tick
/// roll succeeds.
/// </summary>
[TestFixture]
[TestOf(typeof(WornExtinguishComponent))]
public sealed class SpaceBlanketExtinguishTest : GameTest
{
    private const string BlanketProto = "ClothingOuterSpaceBlanket";
    private const string AdvancedBlanketProto = "ClothingOuterSpaceBlanketAdvanced";
    // A test blanket with Probability 1.0 so the extinguish roll is deterministic.
    private const string CertainBlanketProto = "TestSpaceBlanketCertainExtinguish";

    [Test]
    public async Task SpaceBlanketCarriesWornExtinguishAtSeventyPercent()
    {
        await Server.WaitIdleAsync();

        await Server.WaitAssertion(() =>
        {
            var proto = Server.ResolveDependency<IPrototypeManager>();

            Assert.That(proto.TryIndex<EntityPrototype>(BlanketProto, out var blanket), Is.True,
                "ClothingOuterSpaceBlanket should be registered.");
            Assert.That(blanket!.TryGetComponent<WornExtinguishComponent>(out var worn, SEntMan.ComponentFactory), Is.True,
                "Space blanket should carry WornExtinguish (vg13 extinguishingProb).");
            // vg13 extinguishingProb = 70 -> 0.70.
            Assert.That(worn!.Probability, Is.EqualTo(0.70f).Within(0.0001f),
                "Space blanket extinguish chance should be 70% (vg13 miscellaneous.dm:899).");

            // The advanced blanket inherits the same self-extinguish behaviour.
            Assert.That(proto.TryIndex<EntityPrototype>(AdvancedBlanketProto, out var advanced), Is.True,
                "ClothingOuterSpaceBlanketAdvanced should be registered.");
            Assert.That(advanced!.TryGetComponent<WornExtinguishComponent>(out var advWorn, SEntMan.ComponentFactory), Is.True,
                "Advanced space blanket should inherit WornExtinguish.");
            Assert.That(advWorn!.Probability, Is.EqualTo(0.70f).Within(0.0001f),
                "Advanced space blanket extinguish chance should be 70%.");
        });
    }

    [Test]
    public async Task WornBlanketExtinguishesOnFireWearer()
    {
        var flammable = Server.System<FlammableSystem>();
        var inventory = Server.System<InventorySystem>();

        EntityUid wearer = default;
        EntityUid blanket = default;

        await Server.WaitPost(() =>
        {
            wearer = SSpawn("MobHuman");
            blanket = SSpawn(CertainBlanketProto);

            Assert.That(inventory.TryEquip(wearer, blanket, "outerClothing", silent: true, force: true), Is.True,
                "The test blanket should equip into the wearer's outer-clothing slot.");

            // Set the wearer on fire.
            flammable.SetFireStacks(wearer, 5f, ignite: true);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<FlammableComponent>(wearer, out var flam), Is.True,
                "The wearer should be flammable.");
            Assert.That(flam!.OnFire, Is.True, "The wearer should be on fire before the roll.");

            // Drive the exact worn-clothing fire hook that FlammableSystem.Update
            // relays each fire tick. With Probability 1.0 the wearer is extinguished.
            var ev = new GetFireProtectionEvent();
            inventory.RelayEvent((wearer, SComp<InventoryComponent>(wearer)), ev);

            Assert.That(flam.OnFire, Is.False,
                "A worn blanket with a 100% roll should extinguish the on-fire wearer.");
        });

        await Server.WaitPost(() =>
        {
            SEntMan.DeleteEntity(wearer);
        });
    }

    [TestPrototypes]
    private const string Prototypes = @"
# A space blanket whose extinguish roll always succeeds, so the test is deterministic.
- type: entity
  parent: ClothingOuterSpaceBlanket
  id: TestSpaceBlanketCertainExtinguish
  components:
  - type: WornExtinguish
    probability: 1.0
";
}

using Content.IntegrationTests.Fixtures;
using Content.Shared._vg.Lathe;
using Content.Shared.Interaction;
using Content.Shared.Materials;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the autolathe recycler (vg13 FAB_RECYCLER,
/// code/game/machinery/autolathe.dm:33). Handing a finished item to the autolathe
/// should grind it down and bank its raw material into the machine's bin.
/// </summary>
[TestFixture]
[TestOf(typeof(LatheRecyclerComponent))]
public sealed class LatheRecyclerTest : GameTest
{
    [Test]
    public async Task AutolatheHasRecycler()
    {
        EntityUid lathe = default;

        await Server.WaitPost(() =>
        {
            lathe = SSpawn("Autolathe");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<LatheRecyclerComponent>(lathe), Is.True,
                "The autolathe should carry the recycler component (vg13 FAB_RECYCLER).");
        });
    }

    [Test]
    public async Task RecyclingFinishedItemBanksItsMaterial()
    {
        EntityUid lathe = default;
        EntityUid wrench = default;
        EntityUid user = default;
        var materialStorage = SEntMan.System<SharedMaterialStorageSystem>();

        await Server.WaitPost(() =>
        {
            lathe = SSpawn("Autolathe");
            wrench = SSpawn("Wrench"); // PhysicalComposition: Steel 100, no MaterialComponent.
            user = SSpawn("MobHuman");
        });

        // The autolathe's bin starts empty.
        await Server.WaitAssertion(() =>
        {
            Assert.That(materialStorage.GetMaterialAmount(lathe, "Steel"), Is.EqualTo(0),
                "Autolathe bin should start with no steel.");
        });

        await Server.WaitPost(() =>
        {
            var ev = new InteractUsingEvent(user, wrench, lathe, default(EntityCoordinates));
            SEntMan.EventBus.RaiseLocalEvent(lathe, ev);
        });

        // Flush the deletion queue so the recycled wrench is actually gone.
        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            // vg13: materials.removeFrom(O.materials); qdel(O) (rdmachines.dm:334).
            Assert.That(SEntMan.Deleted(wrench), Is.True,
                "Recycling should consume the inserted item.");
            Assert.That(materialStorage.GetMaterialAmount(lathe, "Steel"), Is.EqualTo(100),
                "The wrench's 100 steel should be banked into the autolathe's bin.");
        });
    }

    [Test]
    public async Task RecyclerSkipsRawMaterialStacks()
    {
        EntityUid lathe = default;
        EntityUid sheet = default;
        EntityUid user = default;
        var materialStorage = SEntMan.System<SharedMaterialStorageSystem>();

        await Server.WaitPost(() =>
        {
            lathe = SSpawn("Autolathe");
            // A raw steel sheet carries a MaterialComponent, so the recycler must NOT touch
            // it (vg13: the sheet-insertion branch runs before FAB_RECYCLER, rdmachines.dm:233);
            // it is left to the normal MaterialStorage insertion path.
            sheet = SSpawn("SheetSteel1");
            user = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<MaterialComponent>(sheet), Is.True,
                "Sanity: a steel sheet should be a raw material (MaterialComponent).");
        });

        await Server.WaitPost(() =>
        {
            var ev = new InteractUsingEvent(user, sheet, lathe, default(EntityCoordinates));
            SEntMan.EventBus.RaiseLocalEvent(lathe, ev);
        });

        await RunTicksSync(1);

        await Server.WaitAssertion(() =>
        {
            // The recycler's early-return guard skips MaterialComponent stacks, so it neither
            // destroys the sheet nor banks its material — that delegation belongs to the
            // upstream MaterialStorage insertion path, which the recycler must not duplicate.
            Assert.That(SEntMan.Deleted(sheet), Is.False,
                "The recycler must not consume a raw material stack.");
            Assert.That(materialStorage.GetMaterialAmount(lathe, "Steel"), Is.EqualTo(0),
                "The recycler must not bank a raw material stack (that is MaterialStorage's job).");
        });
    }
}

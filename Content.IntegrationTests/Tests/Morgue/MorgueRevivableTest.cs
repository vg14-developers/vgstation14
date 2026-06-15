#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server.GameTicking;
using Content.Shared.Ghost;
using Content.Shared.Mind;
using Content.Shared.Morgue;
using Content.Shared.Morgue.Components;
using Content.Shared.Players;
using Content.Shared.Storage.EntitySystems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;

namespace Content.IntegrationTests.Tests.Morgue;

/// <summary>
/// Covers the vgstation13 morgue5 ("potential clone candidate") parity gap: a dead body whose
/// player is online but has ghosted out, and whose ghost can still return to the corpse, should
/// drive the morgue's contents indicator to <see cref="MorgueContents.HasRevivable"/>.
/// Ground: code/game/objects/structures/morgue.dm:46-55 (mind_can_reenter -> morgue5).
/// </summary>
[TestFixture]
public sealed class MorgueRevivableTest : GameTest
{
    private const string TestMobProtoId = "MorgueRevivableTestMob";

    // MobState is required for correct determination of whether the player can return to body.
    [TestPrototypes]
    private const string Prototypes = $"""
        - type: entity
          id: {TestMobProtoId}
          components:
          - type: MindContainer
          - type: MobState
        """;

    // A connected client is required so the ghost has a real online player session.
    public override PoolSettings PoolSettings => new()
    {
        DummyTicker = false,
        Connected = true,
        Dirty = true,
    };

    [Test]
    public async Task GhostedOnlineBodyShowsRevivable()
    {
        var pair = Pair;
        var server = pair.Server;

        var entMan = server.ResolveDependency<IEntityManager>();
        var playerMan = server.ResolveDependency<Robust.Server.Player.IPlayerManager>();
        var mindSys = entMan.System<SharedMindSystem>();
        var ghostSys = entMan.System<SharedGhostSystem>();
        var morgueSys = entMan.System<SharedMorgueSystem>();
        var storageSys = entMan.System<SharedEntityStorageSystem>();
        var appearance = entMan.System<SharedAppearanceSystem>();
        var mapData = await pair.CreateTestMap();

        var session = playerMan.Sessions.Single();
        var mindId = session.ContentData()!.Mind!.Value;

        EntityUid morgue = default;
        EntityUid body = default;

        // Give the connected player a body, then insert it into a morgue.
        await server.WaitPost(() =>
        {
            morgue = entMan.SpawnEntity("Morgue", mapData.GridCoords);
            body = entMan.SpawnEntity(TestMobProtoId, mapData.GridCoords);
            mindSys.TransferTo(mindId, body, true);
            storageSys.Insert(body, morgue);
        });
        await pair.RunTicksSync(5);

        // While the player is present in the body, the indicator shows a connected soul (vg13 morgue4).
        await server.WaitAssertion(() =>
        {
            morgueSys.CheckContents(morgue);
            Assert.That(appearance.TryGetData<MorgueContents>(morgue, MorgueVisuals.Contents, out var inBody), Is.True);
            Assert.That(inBody, Is.EqualTo(MorgueContents.HasSoul),
                "A morgue holding a body the player is present in should show HasSoul (vg13 morgue4).");
        });

        // Ghost out of the body as a returnable ghost. SS14 models this with Visit (the body
        // stays OwnedEntity, the ghost is VisitingEntity), mirroring vg13's can_reenter_corpse.
        EntityUid ghost = default;
        await server.WaitPost(() =>
        {
            ghost = entMan.SpawnEntity(GameTicker.ObserverPrototypeName, MapCoordinates.Nullspace);
            ghostSys.SetCanReturnToBody(ghost, true);
            mindSys.Visit(mindId, ghost);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.GetComponent<MindComponent>(mindId).OwnedEntity, Is.EqualTo(body),
                "Ghosting should leave the mind still owning the body.");

            morgueSys.CheckContents(morgue);
            Assert.That(appearance.TryGetData<MorgueContents>(morgue, MorgueVisuals.Contents, out var revivable), Is.True);
            Assert.That(revivable, Is.EqualTo(MorgueContents.HasRevivable),
                "A morgue holding a ghosted-but-online, returnable body should show HasRevivable (vg13 morgue5).");
        });
    }
}

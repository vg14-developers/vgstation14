#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.Server._vg.Harness;
using Content.Shared._vg.Harness;
using Content.Shared.Hands.EntitySystems;
using NUnit.Framework;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

[TestFixture]
public sealed class HarnessExecutorTest : GameTest
{
    [TestPrototypes]
    private const string TestPrototypes = @"
- type: entity
  id: HarnessTestMob
  components:
  - type: DoAfter
  - type: Hands
    hands:
      hand_right:
        location: Right
      hand_left:
        location: Left
    sortedHands:
    - hand_right
    - hand_left
  - type: ComplexInteraction
  - type: MindContainer
  - type: Puller
  - type: Physics
  - type: GravityAffected
";

    [Test]
    public async Task SpawnThenPickupPutsItemInHand()
    {
        var map = await Pair.CreateTestMap();
        var coords = map.GridCoords;

        EntityUid user = default;
        var state = new HarnessRunState();
        HarnessStepExecutor exec = null!;

        await Server.WaitPost(() =>
        {
            user = SEntMan.SpawnAtPosition("HarnessTestMob", coords);
            state.User = user;
            state.SpawnCoords = coords;

            exec = new HarnessStepExecutor(SEntMan);
            exec.Execute(new HarnessStep { Op = "spawn", Proto = "Crowbar", As = "bar" }, state);
            exec.Execute(new HarnessStep { Op = "giveToPlayer", Target = "bar" }, state);
        });

        await RunTicksSync(5);

        await Server.WaitPost(() =>
        {
            var bar = state.Named["bar"];
            var hands = SEntMan.System<SharedHandsSystem>();
            Assert.That(hands.IsHolding(user, bar, out _), Is.True,
                "crowbar should be in a hand after giveToPlayer");
        });
    }
}

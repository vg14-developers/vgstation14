#nullable enable
using System.Numerics;
using Content.Shared._VG.CCVar;
using Content.Shared._VG.Movement.Components;
using Content.Shared.Movement.Systems;
using Robust.Shared.Input;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests.Movement;

/// <summary>
/// Default-on tile movement for mobs (issue #80). Confirms TileMovementComponent rides on
/// BaseMob, that holding a direction lands the player on a tile centre, and that walls do
/// not produce runaway slide state.
/// </summary>
public sealed class TileMovementIntegrationTest : MovementTest
{
    protected override int Tiles => 5;

    [Test]
    public async Task PlayerHasTileMovementByDefault()
    {
        // Every BaseMob descendant should carry the component without any opt-in plumbing.
        Assert.That(SEntMan.HasComponent<TileMovementComponent>(SPlayer), Is.True,
            "MobHuman is missing TileMovementComponent — tile movement is no longer the default for mobs.");
    }

    [Test]
    public async Task PlayerSlidesOneTileAndSnapsToCentre()
    {
        // Snap to tile center first so the slide has a clean origin regardless of the test
        // harness's spawn jitter.
        var pre = Transform.GetWorldPosition(SPlayer);
        var startCentre = new Vector2(MathF.Floor(pre.X) + 0.5f, MathF.Floor(pre.Y) + 0.5f);
        await Server.WaitPost(() => Transform.SetWorldPosition(SPlayer, startCentre));
        await RunTicks(5);

        // Hold east briefly — a single tile at default human sprint speed takes roughly a third
        // of a second; one second is generous enough to cover the slide plus the snap.
        await Move(DirectionFlag.East, 1f);
        // Wait long enough for any in-progress slide to either reach its destination or expire
        // via the hard-duration guard (~0.7s). RunTicks(5) wasn't enough — slides launched in
        // the same tick as the key release can persist until they self-terminate.
        await RunSeconds(1f);

        var post = Transform.GetWorldPosition(SPlayer);
        var fractX = post.X - MathF.Floor(post.X);
        var fractY = post.Y - MathF.Floor(post.Y);

        Assert.Multiple(() =>
        {
            Assert.That(fractX, Is.EqualTo(0.5f).Within(0.05f),
                "Player did not snap to a tile centre on the X axis after a tile slide.");
            Assert.That(fractY, Is.EqualTo(0.5f).Within(0.05f),
                "Player drifted off the original row during tile movement.");
            Assert.That(post.X - startCentre.X, Is.GreaterThan(0.5f),
                "Player did not actually advance east during the slide.");
        });

        var tileMovement = Comp<TileMovementComponent>(Player);
        Assert.That(tileMovement.SlideActive, Is.False,
            "Slide should have terminated after the key was released and the tile was reached.");
    }

    [Test]
    public async Task SlideAgainstWallDoesNotLeaveSlideStuckOn()
    {
        // Snap to a known centre adjacent to the right-side wall so the next eastward slide
        // is guaranteed to collide. AddWalls = true gives us a wall at x = Tiles.
        var pre = Transform.GetWorldPosition(SPlayer);
        var centre = new Vector2(MathF.Floor(pre.X) + 0.5f, MathF.Floor(pre.Y) + 0.5f);
        var againstWall = centre + new Vector2(Tiles - 1, 0);
        await Server.WaitPost(() => Transform.SetWorldPosition(SPlayer, againstWall));
        await RunTicks(5);

        // Push east into the wall for well over the hard-duration limit (~0.7s at sprint speed
        // * 3x multiplier). The slide must end either by no-progress detection or the hard
        // duration cap — otherwise tile-stuck mobs would spin forever.
        await Move(DirectionFlag.East, 2f);
        // Run a full second after key release so any slide that happened to start in the last
        // tick before key-up has time to expire via the hard-duration guard (~0.7s budget).
        await RunSeconds(1f);

        var tileMovement = Comp<TileMovementComponent>(Player);
        Assert.That(tileMovement.SlideActive, Is.False,
            "A blocked slide failed to terminate within the hard-duration guard.");

        var post = Transform.GetWorldPosition(SPlayer);
        var fractX = post.X - MathF.Floor(post.X);
        Assert.That(fractX, Is.EqualTo(0.5f).Within(0.1f),
            "Player came to rest off-centre after colliding with a wall.");
    }

    [Test]
    public async Task ContinuousSlideNeverFalselyBlocksOrSnapsBackward()
    {
        // Regression for the diagonal/straight-line rubberband. Root cause: a slide's first tick
        // had not been integrated by physics yet, so a no-progress check misread the freely-moving
        // mob as wedged and latched BlockedThisSlide. A spurious block let a mid-tile key release
        // end the slide early, and the snap-to-nearest-centre then jumped the body *backward* to
        // the tile it came from. The bug only surfaced on a *continuation* slide (every tile after
        // the first during continuous movement), so we drive several tiles in open space.
        //
        // We assert the root-cause invariant directly — BlockedThisSlide must never latch while
        // sliding through open floor — because the visible backward snap is phase-sensitive (it
        // only fires when the release lands in a tile's first half) and so makes a flaky signal.
        // The block flag is deterministic and is exactly what the fix governs.
        var pre = Transform.GetWorldPosition(SPlayer);
        var startCentre = new Vector2(MathF.Floor(pre.X) + 0.5f, MathF.Floor(pre.Y) + 0.5f);
        await Server.WaitPost(() => Transform.SetWorldPosition(SPlayer, startCentre));
        await RunTicks(5);

        await SetMovementKey(DirectionFlag.East, BoundKeyState.Down);

        // Travel ~3 tiles east. Tiles=5 with walls at +/-5, so this stays well clear of the wall
        // (and thus of any *legitimate* block). Cap on ticks so a stuck slide can't hang the test.
        var maxX = startCentre.X;
        var sampledContinuation = false;
        for (var i = 0; i < 60 && maxX - startCentre.X < 3.0f; i++)
        {
            await RunTicks(1);

            var x = Transform.GetWorldPosition(SPlayer).X;
            // No backward motion, ever: a mob moving east must never retreat west of the furthest
            // east it has reached. Cheap secondary guard against the visible snap if it does fire.
            Assert.That(x, Is.GreaterThanOrEqualTo(maxX - 0.02f),
                $"Player snapped backward at tick {i}: x={x:F3} after reaching {maxX:F3}.");
            maxX = MathF.Max(maxX, x);

            var tile = SEntMan.GetComponent<TileMovementComponent>(SPlayer);
            if (tile.SlideActive && maxX - startCentre.X > 1.1f)
            {
                sampledContinuation = true;
                Assert.That(tile.BlockedThisSlide, Is.False,
                    $"BlockedThisSlide latched on a mob sliding through open floor (tick {i}, x={x:F3}). " +
                    "The no-progress detector fired on a slide's first tick before it could move.");
            }
        }

        Assert.That(sampledContinuation, Is.True,
            "Player never reached a continuation slide in open floor — test exercised nothing.");

        // And it still settles cleanly on a centre when the key is released.
        await SetMovementKey(DirectionFlag.East, BoundKeyState.Up);
        await RunSeconds(1f);
        var post = Transform.GetWorldPosition(SPlayer);
        Assert.That(post.X - MathF.Floor(post.X), Is.EqualTo(0.5f).Within(0.05f),
            "Player did not settle on a tile centre after the slide ended.");
    }

    [Test]
    public async Task TryQueueTileSlideSeedsAOneTileSlide()
    {
        // NPC steering path: TryQueueTileSlide should seed Origin/Destination one tile away
        // from the entity's current position, mark the slide active, and dirty the component.
        // Drives the AI-compat half of issue #80, complementing the player-input tests above.
        var pre = Transform.GetWorldPosition(SPlayer);
        var startCentre = new Vector2(MathF.Floor(pre.X) + 0.5f, MathF.Floor(pre.Y) + 0.5f);
        await Server.WaitPost(() => Transform.SetWorldPosition(SPlayer, startCentre));
        await RunTicks(5);

        var mover = Server.System<SharedMoverController>();
        var queued = false;
        await Server.WaitPost(() => queued = mover.TryQueueTileSlide(SPlayer, Vector2.UnitX));
        Assert.That(queued, Is.True, "TryQueueTileSlide returned false on a stationary grounded mob.");

        var tileMovement = Comp<TileMovementComponent>(Player);
        Assert.Multiple(() =>
        {
            Assert.That(tileMovement.SlideActive, Is.True,
                "TryQueueTileSlide did not flip SlideActive on.");
            Assert.That(tileMovement.Destination.X - tileMovement.Origin.Position.X, Is.EqualTo(1f).Within(0.01f),
                "Queued slide did not target the tile one east of the seed position.");
        });

        // A second TryQueueTileSlide on an already-sliding mob must be rejected so two
        // overlapping destinations don't fight for the same body.
        var requeued = true;
        await Server.WaitPost(() => requeued = mover.TryQueueTileSlide(SPlayer, Vector2.UnitX));
        Assert.That(requeued, Is.False,
            "TryQueueTileSlide accepted a re-queue while a slide was already active.");
    }

    [Test]
    public async Task TileMovementDisabledRevertsToFreeMovement()
    {
        // Master switch off: no mob should produce a tile slide, by player input or NPC seeding.
        // The pair auto-reverts modified server cvars on recycle, so no manual cleanup is needed.
        await Server.WaitPost(() => Server.CfgMan.SetCVar(TileMovementCCVars.TileMovement, false));

        var pre = Transform.GetWorldPosition(SPlayer);
        var startCentre = new Vector2(MathF.Floor(pre.X) + 0.5f, MathF.Floor(pre.Y) + 0.5f);
        await Server.WaitPost(() => Transform.SetWorldPosition(SPlayer, startCentre));
        await RunTicks(5);

        // NPC seeding path must refuse to queue a slide while the feature is disabled, so steering
        // falls back to upstream free movement.
        var mover = Server.System<SharedMoverController>();
        var queued = true;
        await Server.WaitPost(() => queued = mover.TryQueueTileSlide(SPlayer, Vector2.UnitX));
        Assert.That(queued, Is.False,
            "TryQueueTileSlide queued a slide while tile movement was disabled.");

        // Holding a direction must drive free movement, never a tile slide.
        await Move(DirectionFlag.East, 0.5f);
        var tileMovement = Comp<TileMovementComponent>(Player);
        Assert.That(tileMovement.SlideActive, Is.False,
            "A tile slide activated while tile movement was disabled.");
    }

    [Test]
    public async Task DiagonalDisabledCollapsesPlayerSlideToCardinal()
    {
        // With diagonals disabled, a player's diagonal input collapses to the horizontal cardinal,
        // so the mob advances east and never leaves its starting row.
        await Server.WaitPost(() => Server.CfgMan.SetCVar(TileMovementCCVars.TileMovementDiagonal, false));

        var pre = Transform.GetWorldPosition(SPlayer);
        var startCentre = new Vector2(MathF.Floor(pre.X) + 0.5f, MathF.Floor(pre.Y) + 0.5f);
        await Server.WaitPost(() => Transform.SetWorldPosition(SPlayer, startCentre));
        await RunTicks(5);

        await Move(DirectionFlag.NorthEast, 1f);
        await RunSeconds(1f);

        var post = Transform.GetWorldPosition(SPlayer);
        Assert.Multiple(() =>
        {
            Assert.That(post.X - startCentre.X, Is.GreaterThan(0.5f),
                "Player did not advance east on the collapsed cardinal slide.");
            Assert.That(post.Y, Is.EqualTo(startCentre.Y).Within(0.05f),
                "Player moved off the starting row — diagonal input was not collapsed to cardinal.");
        });
    }

    [Test]
    public async Task DiagonalDisabledStillAllowsNpcDiagonalSlide()
    {
        // The diagonal toggle is player-only: NPC slides seeded through TryQueueTileSlide keep
        // their diagonal destination even with the player diagonal CVar off.
        await Server.WaitPost(() => Server.CfgMan.SetCVar(TileMovementCCVars.TileMovementDiagonal, false));

        var pre = Transform.GetWorldPosition(SPlayer);
        var startCentre = new Vector2(MathF.Floor(pre.X) + 0.5f, MathF.Floor(pre.Y) + 0.5f);
        await Server.WaitPost(() => Transform.SetWorldPosition(SPlayer, startCentre));
        await RunTicks(5);

        var mover = Server.System<SharedMoverController>();
        var queued = false;
        await Server.WaitPost(() => queued = mover.TryQueueTileSlide(SPlayer, new Vector2(1, 1)));
        Assert.That(queued, Is.True,
            "TryQueueTileSlide refused a diagonal NPC slide while the player diagonal toggle was off.");

        // Assert the seeded destination directly (no ticks) — the player toggle must not collapse it.
        var tileMovement = Comp<TileMovementComponent>(Player);
        Assert.Multiple(() =>
        {
            Assert.That(tileMovement.Destination.X - tileMovement.Origin.Position.X, Is.EqualTo(1f).Within(0.01f),
                "NPC diagonal slide lost its X step.");
            Assert.That(tileMovement.Destination.Y - tileMovement.Origin.Position.Y, Is.EqualTo(1f).Within(0.01f),
                "NPC diagonal slide was wrongly collapsed to cardinal — the player toggle leaked onto NPCs.");
        });
    }
}

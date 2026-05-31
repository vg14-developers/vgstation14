using System.Numerics;
using Content.Shared.Movement.Systems;
using NUnit.Framework;

namespace Content.Tests.Shared.Movement;

[TestFixture]
public sealed class TileMovementTest
{
    [TestCase(0f, 0f, 0.5f, 0.5f)]
    [TestCase(0.5f, 0.5f, 0.5f, 0.5f)]
    [TestCase(0.9f, 0.1f, 0.5f, 0.5f)]
    [TestCase(1.0f, 1.0f, 1.5f, 1.5f)]
    [TestCase(2.7f, -0.3f, 2.5f, -0.5f)]
    [TestCase(-1.0f, -1.0f, -0.5f, -0.5f)]
    [TestCase(-0.5f, -2.49f, -0.5f, -2.5f)]
    public void SnapCoordinatesToTileLandsOnTileCentre(float inX, float inY, float expX, float expY)
    {
        var snapped = SharedMoverController.SnapCoordinatesToTile(new Vector2(inX, inY));

        Assert.That(snapped.X, Is.EqualTo(expX).Within(0.001f));
        Assert.That(snapped.Y, Is.EqualTo(expY).Within(0.001f));
    }

    [Test]
    public void SnapCoordinatesToTileIsIdempotent()
    {
        var first = SharedMoverController.SnapCoordinatesToTile(new Vector2(3.7f, -2.2f));
        var second = SharedMoverController.SnapCoordinatesToTile(first);

        Assert.That(second, Is.EqualTo(first));
    }

    // Diagonal inputs collapse to the horizontal cardinal (matching DirVecForButtons' own
    // x-priority rule); pure cardinal and zero inputs pass through untouched. This is the
    // player-only diagonal suppression used when game.tile_movement_diagonal is off.
    [TestCase(1f, 1f, 1f, 0f)] // NE -> E
    [TestCase(-1f, 1f, -1f, 0f)] // NW -> W
    [TestCase(1f, -1f, 1f, 0f)] // SE -> E
    [TestCase(-1f, -1f, -1f, 0f)] // SW -> W
    [TestCase(0.70710678f, 0.70710678f, 1f, 0f)] // normalized diagonal -> E
    [TestCase(1f, 0f, 1f, 0f)] // cardinal E unchanged
    [TestCase(-1f, 0f, -1f, 0f)] // cardinal W unchanged
    [TestCase(0f, 1f, 0f, 1f)] // cardinal N unchanged
    [TestCase(0f, -1f, 0f, -1f)] // cardinal S unchanged
    [TestCase(0f, 0f, 0f, 0f)] // zero unchanged
    public void CollapseToCardinalDropsDiagonalToHorizontal(float inX, float inY, float expX, float expY)
    {
        var result = SharedMoverController.CollapseToCardinal(new Vector2(inX, inY));

        Assert.That(result.X, Is.EqualTo(expX).Within(0.001f));
        Assert.That(result.Y, Is.EqualTo(expY).Within(0.001f));
    }
}

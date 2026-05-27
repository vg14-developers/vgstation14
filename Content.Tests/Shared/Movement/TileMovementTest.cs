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
}

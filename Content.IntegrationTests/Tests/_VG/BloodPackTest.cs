using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._VG.Medical;
using Content.Shared.Chemistry.EntitySystems;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Integration tests for the BloodPack item (issue #143).
/// Verifies that a BloodPack entity spawns, holds 200u, and exposes blood-type metadata.
/// </summary>
[TestFixture]
[TestOf(typeof(BloodPackComponent))]
public sealed class BloodPackTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutionContainer = default!;

    [Test]
    public async Task BloodPackSpawnsWithCorrectVolume()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BloodPack");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "BloodPack entity should exist after spawn.");

            Assert.That(SEntMan.TryGetComponent<BloodPackComponent>(uid, out var packComp), Is.True,
                "BloodPack entity should have BloodPackComponent.");

            Assert.That(packComp!.Cut, Is.False, "Freshly spawned pack should not be cut.");
            Assert.That(packComp.Holes, Is.EqualTo(0), "Freshly spawned pack should have 0 holes.");

            // Verify the solution exists and holds 200u.
            Assert.That(_solutionContainer.TryGetSolution(uid, "solution", out _, out var solution), Is.True,
                "BloodPack should have a solution named 'solution'.");

            Assert.That(solution!.MaxVolume, Is.EqualTo(Content.Shared.FixedPoint.FixedPoint2.New(200)),
                "BloodPack max volume should be 200u.");

            Assert.That(solution.Volume, Is.EqualTo(Content.Shared.FixedPoint.FixedPoint2.New(200)),
                "Freshly spawned BloodPack should contain 200u.");
        });
    }

    [Test]
    public async Task BloodPackHasBloodTypeMetadata()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BloodPack");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<BloodPackComponent>(uid, out var packComp), Is.True,
                "BloodPack entity should have BloodPackComponent.");

            // The prototype sets BloodType = "O+".
            Assert.That(packComp!.BloodType, Is.EqualTo("O+"),
                "BloodPack blood type should match prototype default.");
        });
    }

    [Test]
    public async Task BloodPackHasFitsInIVDripComponent()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("BloodPack");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<FitsInIVDripComponent>(uid), Is.True,
                "BloodPack should have FitsInIVDripComponent for IV drip compatibility.");
        });
    }
}

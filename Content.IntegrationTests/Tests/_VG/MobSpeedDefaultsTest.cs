using Content.IntegrationTests.Fixtures;
using Content.Shared.Movement.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._VG;

/// <summary>
/// Regression guard for issue #105 — the default mob walk/sprint speeds are
/// retuned to the /vg/station13 baseline (4.0 / 7.0). Locks both the C# const
/// fallbacks and the inherited values on a spawned MobHuman, since both paths
/// affect player movement.
/// </summary>
[TestFixture]
[TestOf(typeof(MovementSpeedModifierComponent))]
public sealed class MobSpeedDefaultsTest : GameTest
{
    private const float ExpectedWalkSpeed = 4.0f;
    private const float ExpectedSprintSpeed = 7.0f;

    [Test]
    public void DefaultConstantsMatchBaseline()
    {
        Assert.Multiple(() =>
        {
            Assert.That(MovementSpeedModifierComponent.DefaultBaseWalkSpeed,
                Is.EqualTo(ExpectedWalkSpeed),
                "DefaultBaseWalkSpeed has drifted from the /vg/ baseline. " +
                "An upstream sync likely reset it.");

            Assert.That(MovementSpeedModifierComponent.DefaultBaseSprintSpeed,
                Is.EqualTo(ExpectedSprintSpeed),
                "DefaultBaseSprintSpeed has drifted from the /vg/ baseline. " +
                "An upstream sync likely reset it.");
        });
    }

    [Test]
    public async Task MobHumanInheritsBaselineSpeed()
    {
        EntityUid uid = default;

        await Server.WaitPost(() =>
        {
            uid = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.TryGetComponent<MovementSpeedModifierComponent>(uid, out var move), Is.True,
                "MobHuman should carry a MovementSpeedModifier component inherited from BaseMob.");

            Assert.Multiple(() =>
            {
                Assert.That(move!.BaseWalkSpeed, Is.EqualTo(ExpectedWalkSpeed),
                    "MobHuman walk speed should track the /vg/ baseline. " +
                    "If a species or intermediate prototype now sets baseWalkSpeed explicitly, " +
                    "either remove that override or update this test.");

                Assert.That(move.BaseSprintSpeed, Is.EqualTo(ExpectedSprintSpeed),
                    "MobHuman sprint speed should track the /vg/ baseline.");
            });
        });
    }
}

#nullable enable
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Shared._vg.Tools;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the silicate sprayer + silicate tank window-repair loop.
/// Mirrors vg13 /obj/item/device/silicate_sprayer and
/// /obj/structure/reagent_dispensers/silicate.
/// </summary>
[TestFixture]
[TestOf(typeof(SilicateSprayerComponent))]
public sealed class SilicateSprayerTest : GameTest
{
    [SidedDependency(Side.Server)] private readonly SharedSolutionContainerSystem _solutions = default!;
    [SidedDependency(Side.Server)] private readonly DamageableSystem _damageable = default!;

    private static readonly ProtoId<DamageTypePrototype> BluntDamageType = "Blunt";

    private FixedPoint2 GetSilicate(EntityUid uid, string solution)
    {
        Assert.That(_solutions.TryGetSolution(uid, solution, out _, out var sol), Is.True,
            $"Entity should have a '{solution}' solution.");
        return sol!.GetTotalPrototypeQuantity("Silicate");
    }

    [Test]
    public async Task FilledSprayerHoldsFiftyUnits()
    {
        EntityUid sprayer = default;
        await Server.WaitPost(() => sprayer = SSpawn("SilicateSprayer"));

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.HasComponent<SilicateSprayerComponent>(sprayer), Is.True,
                "SilicateSprayer should have the marker component.");
            Assert.That(GetSilicate(sprayer, "silicate"), Is.EqualTo(FixedPoint2.New(50)),
                "A filled sprayer should hold 50u of silicate (vg13 max_silicate).");
        });
    }

    [Test]
    public async Task EmptySprayerStartsEmpty()
    {
        EntityUid sprayer = default;
        await Server.WaitPost(() => sprayer = SSpawn("SilicateSprayerEmpty"));

        await Server.WaitAssertion(() =>
            Assert.That(GetSilicate(sprayer, "silicate"), Is.EqualTo(FixedPoint2.Zero),
                "An empty sprayer should start with no silicate."));
    }

    [Test]
    public async Task TankHoldsThousandUnits()
    {
        EntityUid tank = default;
        await Server.WaitPost(() => tank = SSpawn("SilicateTankFull"));

        await Server.WaitAssertion(() =>
            Assert.That(GetSilicate(tank, "tank"), Is.EqualTo(FixedPoint2.New(1000)),
                "A full silicate tank should hold 1000u (vg13 add_reagent SILICATE 1000)."));
    }

    [Test]
    public async Task SprayingDamagedWindowRepairsItAndSpendsSilicate()
    {
        EntityUid sprayer = default;
        EntityUid window = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            user = SSpawn("MobHuman");
            var coords = SEntMan.GetComponent<TransformComponent>(user).Coordinates;
            window = SSpawnAtPosition("Window", coords);
            sprayer = SSpawn("SilicateSprayer");

            var damageType = Server.ProtoMan.Index(BluntDamageType);
            _damageable.TryChangeDamage(window, new DamageSpecifier(damageType, FixedPoint2.New(20)), ignoreResistances: true);
        });

        await RunTicksSync(5);

        FixedPoint2 damageBefore = default;
        await Server.WaitAssertion(() =>
        {
            damageBefore = _damageable.GetTotalDamage(window);
            Assert.That(damageBefore, Is.GreaterThan(FixedPoint2.Zero), "Window should be damaged before repair.");
        });

        await Server.WaitPost(() =>
        {
            var ev = new AfterInteractEvent(user, sprayer, window, default(EntityCoordinates), canReach: true);
            SEntMan.EventBus.RaiseLocalEvent(sprayer, ev);
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
        {
            var damageAfter = _damageable.GetTotalDamage(window);
            Assert.That(damageAfter, Is.LessThan(damageBefore), "Spraying a damaged window should reduce its damage.");

            // vg13: silicate spent = damage repaired * SILICATE_PER_DAMAGE (0.05).
            var repaired = damageBefore - damageAfter;
            var expectedSpent = repaired * FixedPoint2.New(0.05);
            var remaining = GetSilicate(sprayer, "silicate");
            Assert.That(remaining, Is.EqualTo(FixedPoint2.New(50) - expectedSpent),
                "Silicate spent should equal repaired damage times 0.05 (vg13 SILICATE_PER_DAMAGE).");
        });
    }

    [Test]
    public async Task UndamagedWindowConsumesNoSilicate()
    {
        EntityUid sprayer = default;
        EntityUid window = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            user = SSpawn("MobHuman");
            var coords = SEntMan.GetComponent<TransformComponent>(user).Coordinates;
            window = SSpawnAtPosition("Window", coords);
            sprayer = SSpawn("SilicateSprayer");

            var ev = new AfterInteractEvent(user, sprayer, window, default(EntityCoordinates), canReach: true);
            SEntMan.EventBus.RaiseLocalEvent(sprayer, ev);
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
            Assert.That(GetSilicate(sprayer, "silicate"), Is.EqualTo(FixedPoint2.New(50)),
                "Spraying an undamaged window should not consume silicate (vg13 already-perfect short-circuit)."));
    }

    [Test]
    public async Task RefillingEmptySprayerFromTankFillsToMax()
    {
        EntityUid sprayer = default;
        EntityUid tank = default;
        EntityUid user = default;

        await Server.WaitPost(() =>
        {
            user = SSpawn("MobHuman");
            var coords = SEntMan.GetComponent<TransformComponent>(user).Coordinates;
            tank = SSpawnAtPosition("SilicateTankFull", coords);
            sprayer = SSpawn("SilicateSprayerEmpty");

            // Held refillable (sprayer) clicked on a drainable tank pulls reagent into the sprayer.
            var ev = new AfterInteractEvent(user, sprayer, tank, default(EntityCoordinates), canReach: true);
            SEntMan.EventBus.RaiseLocalEvent(sprayer, ev);
        });

        await RunTicksSync(5);

        await Server.WaitAssertion(() =>
            Assert.That(GetSilicate(sprayer, "silicate"), Is.EqualTo(FixedPoint2.New(50)),
                "Refilling an empty sprayer at a tank should fill it to its 50u max (vg13 attackby refill)."));
    }
}

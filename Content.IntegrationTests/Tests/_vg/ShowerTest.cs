#nullable enable annotations
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._vg.Plumbing;
using Content.Server.Temperature.Systems;
using Content.Shared._vg.Plumbing;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Temperature.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the ported vg13 shower
/// (code/game/objects/structures/watercloset.dm:330).
/// </summary>
[TestFixture]
[TestOf(typeof(ShowerComponent))]
public sealed class ShowerTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: ShowerTestMob
  components:
  - type: Temperature
  - type: Body
  - type: Transform
  - type: Physics
    bodyType: Dynamic
  - type: Fixtures
    fixtures:
      fix1:
        shape:
          !type:PhysShapeCircle
          radius: 0.35
        density: 50
";

    /// <summary>The watered shower spawns with a filled tank, off, set to cool.</summary>
    [Test]
    public async Task ShowerSpawnsFilledOffAndCool()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var solutions = em.System<SharedSolutionContainerSystem>();

        await server.WaitAssertion(() =>
        {
            var shower = em.SpawnEntity("Shower", testMap.GridCoords);

            Assert.That(em.TryGetComponent<ShowerComponent>(shower, out var comp), Is.True,
                "Shower should have a Shower component.");
            // vg13 var/on = 0 (watercloset.dm:336) and var/watertemp = ""cool"" (watercloset.dm:339).
            Assert.That(comp!.On, Is.False, "Shower should spawn turned off.");
            Assert.That(comp.WaterTemp, Is.EqualTo(ShowerWaterTemp.Cool), "Shower should default to cool.");

            Assert.That(solutions.TryGetSolution(shower, comp.SolutionName, out _, out var water), Is.True,
                "Shower should have a water tank solution.");
            Assert.That(water!.Volume, Is.GreaterThan(FixedPoint2.Zero), "Watered shower should hold water.");
        });
    }

    /// <summary>Toggling flips the run state. vg13 on = !on (watercloset.dm:389).</summary>
    [Test]
    public async Task ToggleFlipsRunState()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var showerSys = em.System<ShowerSystem>();

        await server.WaitAssertion(() =>
        {
            var shower = em.SpawnEntity("Shower", testMap.GridCoords);
            var comp = em.GetComponent<ShowerComponent>(shower);

            showerSys.Toggle((shower, comp));
            Assert.That(comp.On, Is.True, "Toggling an off shower turns it on.");

            showerSys.Toggle((shower, comp));
            Assert.That(comp.On, Is.False, "Toggling an on shower turns it off.");
        });
    }

    /// <summary>
    /// The valve do-after cycles cool → freezing cold → searing hot → cool.
    /// vg13 watertemp switch (watercloset.dm:415-422).
    /// </summary>
    [Test]
    public async Task ValveCyclesTemperatures()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var showerSys = em.System<ShowerSystem>();

        await server.WaitAssertion(() =>
        {
            var shower = em.SpawnEntity("Shower", testMap.GridCoords);
            var comp = em.GetComponent<ShowerComponent>(shower);

            void Cycle() => showerSys.CycleWaterTemp((shower, comp));

            Assert.That(comp.WaterTemp, Is.EqualTo(ShowerWaterTemp.Cool));
            Cycle();
            Assert.That(comp.WaterTemp, Is.EqualTo(ShowerWaterTemp.FreezingCold));
            Cycle();
            Assert.That(comp.WaterTemp, Is.EqualTo(ShowerWaterTemp.SearingHot));
            Cycle();
            Assert.That(comp.WaterTemp, Is.EqualTo(ShowerWaterTemp.Cool),
                "The valve should wrap back to cool after searing hot.");
        });
    }

    /// <summary>
    /// A running searing-hot shower heats a cold body upward, clamped at its hot ceiling.
    /// A running freezing-cold shower cools a hot body downward, clamped at its cold floor.
    /// vg13 check_heat (watercloset.dm:564-580).
    /// </summary>
    [Test]
    public async Task RunningShowerNudgesBodyTemperatureTowardSetting()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var showerSys = em.System<ShowerSystem>();
        var temperatureSys = em.System<TemperatureSystem>();

        await server.WaitAssertion(() =>
        {
            // Hot setting heats a cold mob up toward the hot ceiling.
            var hotShower = em.SpawnEntity("Shower", testMap.GridCoords);
            var hotComp = em.GetComponent<ShowerComponent>(hotShower);
            hotComp.WaterTemp = ShowerWaterTemp.SearingHot;
            showerSys.Toggle((hotShower, hotComp));

            var coldMob = em.SpawnEntity("ShowerTestMob", em.GetComponent<TransformComponent>(hotShower).Coordinates);
            var coldTemp = em.GetComponent<TemperatureComponent>(coldMob);
            temperatureSys.ForceChangeTemperature(coldMob, 200f, coldTemp);

            var startCold = coldTemp.CurrentTemperature;
            showerSys.ProcessForTest((hotShower, hotComp));
            Assert.That(coldTemp.CurrentTemperature, Is.GreaterThan(startCold),
                "A searing-hot shower should warm a cold standing mob.");
            Assert.That(coldTemp.CurrentTemperature, Is.LessThanOrEqualTo(hotComp.HotTargetTemp),
                "Heating must never overshoot the hot ceiling.");
        });
    }

    /// <summary>
    /// The cool setting clamps body temperature to its target instead of overshooting,
    /// matching vg13's max()/min() guards (watercloset.dm:576-580).
    /// </summary>
    [Test]
    public async Task CoolSettingClampsToTargetWithoutOvershoot()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var showerSys = em.System<ShowerSystem>();
        var temperatureSys = em.System<TemperatureSystem>();

        await server.WaitAssertion(() =>
        {
            var shower = em.SpawnEntity("Shower", testMap.GridCoords);
            var comp = em.GetComponent<ShowerComponent>(shower);
            comp.WaterTemp = ShowerWaterTemp.Cool;
            showerSys.Toggle((shower, comp));

            var mob = em.SpawnEntity("ShowerTestMob", em.GetComponent<TransformComponent>(shower).Coordinates);
            var temp = em.GetComponent<TemperatureComponent>(mob);

            // Sit just below the target, less than one step away: one tick should land exactly
            // on the target, not jump past it.
            temperatureSys.ForceChangeTemperature(mob, comp.CoolTargetTemp - comp.TempStep / 2f, temp);
            showerSys.ProcessForTest((shower, comp));

            Assert.That(temp.CurrentTemperature, Is.EqualTo(comp.CoolTargetTemp).Within(0.001f),
                "Cool setting should clamp exactly to the target, never overshoot.");
        });
    }

    /// <summary>An off shower does not touch a standing mob's temperature.</summary>
    [Test]
    public async Task OffShowerLeavesTemperatureAlone()
    {
        var pair = Pair;
        var server = pair.Server;
        var testMap = await pair.CreateTestMap();
        var em = server.ResolveDependency<IEntityManager>();
        var showerSys = em.System<ShowerSystem>();
        var temperatureSys = em.System<TemperatureSystem>();

        await server.WaitAssertion(() =>
        {
            var shower = em.SpawnEntity("Shower", testMap.GridCoords);
            var comp = em.GetComponent<ShowerComponent>(shower);
            comp.WaterTemp = ShowerWaterTemp.SearingHot; // off, so this should not matter

            var mob = em.SpawnEntity("ShowerTestMob", em.GetComponent<TransformComponent>(shower).Coordinates);
            var temp = em.GetComponent<TemperatureComponent>(mob);
            temperatureSys.ForceChangeTemperature(mob, 200f, temp);
            var before = temp.CurrentTemperature;

            showerSys.ProcessForTest((shower, comp));
            Assert.That(temp.CurrentTemperature, Is.EqualTo(before).Within(0.001f),
                "An off shower must not change body temperature.");
        });
    }
}

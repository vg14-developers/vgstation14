#nullable enable
using System.Linq;
using Content.Server._vg.Power.Generation;
using Content.Server.Power.Components;
using Content.IntegrationTests.Fixtures;
using Content.Shared._vg.Power.Generation;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Research.Prototypes;
using Content.Shared.StepTrigger.Components;
using Content.Shared.StepTrigger.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the treadmill generator. Verifies the entity spawns with the
/// expected power/step-trigger wiring, that a running mob banks power into the supplier
/// and an exhausted mob does not, and that the board is lathe-craftable and research-gated.
/// </summary>
[TestFixture]
[TestOf(typeof(TreadmillComponent))]
public sealed class TreadmillTest : GameTest
{
    [Test]
    public async Task TreadmillSpawnsWithPowerAndStepTriggerWiring()
    {
        EntityUid uid = default;

        await Server.WaitPost(() => uid = SSpawn("Treadmill"));

        await Server.WaitAssertion(() =>
        {
            Assert.That(SEntMan.EntityExists(uid), Is.True, "Treadmill should spawn.");

            Assert.That(STryComp<TreadmillComponent>(uid, out _), Is.True,
                "Treadmill should carry TreadmillComponent.");

            Assert.That(STryComp<PowerSupplierComponent>(uid, out var supplier), Is.True,
                "Treadmill must be a power supplier so it can feed the power network.");
            Assert.That(supplier!.MaxSupply, Is.EqualTo(0f),
                "A treadmill nobody is running on should supply no power.");

            Assert.That(SEntMan.HasComponent<StepTriggerComponent>(uid), Is.True,
                "Treadmill needs a StepTrigger so running across it produces power.");
        });
    }

    [Test]
    public async Task RunnerStepBanksPowerIntoSupplier()
    {
        EntityUid treadmill = default;
        EntityUid runner = default;

        await Server.WaitPost(() =>
        {
            treadmill = SSpawn("Treadmill");
            runner = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            var supplier = SEntMan.GetComponent<PowerSupplierComponent>(treadmill);
            Assert.That(supplier.MaxSupply, Is.EqualTo(0f), "Precondition: no power before any step.");

            var ev = new StepTriggeredOffEvent(treadmill, runner);
            SEntMan.EventBus.RaiseLocalEvent(treadmill, ref ev);

            Assert.That(supplier.MaxSupply, Is.GreaterThan(0f),
                "A fed, alive runner stepping on the treadmill should bank power into the supplier.");
            Assert.That(supplier.Enabled, Is.True,
                "Banking power should enable the supplier so it actually flows onto the network.");
        });
    }

    [Test]
    public async Task ExhaustedRunnerProducesNoPower()
    {
        EntityUid treadmill = default;
        EntityUid runner = default;

        await Server.WaitPost(() =>
        {
            treadmill = SSpawn("Treadmill");
            runner = SSpawn("MobHuman");
        });

        await Server.WaitAssertion(() =>
        {
            // Drain the runner's hunger below the per-step cost.
            var hungerSys = SEntMan.System<HungerSystem>();
            var hunger = SEntMan.GetComponent<HungerComponent>(runner);
            hungerSys.SetHunger(runner, 0f, hunger);

            var supplier = SEntMan.GetComponent<PowerSupplierComponent>(treadmill);

            var ev = new StepTriggeredOffEvent(treadmill, runner);
            SEntMan.EventBus.RaiseLocalEvent(treadmill, ref ev);

            Assert.That(supplier.MaxSupply, Is.EqualTo(0f),
                "An exhausted (out-of-food) runner should generate no power, matching vg13's burn_calories gate.");
        });
    }

    [Test]
    public async Task TreadmillBoardIsLatheCraftableAndResearchGated()
    {
        await Server.WaitAssertion(() =>
        {
            var boardRecipeId = "TreadmillMachineCircuitBoard";
            var researchId = "PowerGeneration";

            Assert.That(SProtoMan.TryIndex<LatheRecipePrototype>(boardRecipeId, out var recipe), Is.True,
                "A lathe recipe for the treadmill board should exist.");
            Assert.That(recipe!.Result?.Id, Is.EqualTo(boardRecipeId),
                "The lathe recipe should produce the treadmill machine board.");

            Assert.That(SProtoMan.TryIndex<TechnologyPrototype>(researchId, out var tech), Is.True);
            Assert.That(tech!.RecipeUnlocks.Any(r => r.Id == boardRecipeId), Is.True,
                "PowerGeneration research should unlock the treadmill board recipe.");
        });
    }
}

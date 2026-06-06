#nullable enable
using System.Collections.Generic;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server._vg.Arcade;
using Content.Server.Arcade.SpaceVillain;
using Content.Shared.Emp;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._vg;

/// <summary>
/// Integration tests for the EMP prize-dispensing port. vg13 parity:
/// <c>/datum/arcade_game/space_villain/emp_act</c> in
/// <c>code/game/machinery/computer/arcade/arcade_game.dm</c> — an EMP makes a
/// Space Villain arcade call <c>dispense_prize</c> a random number of times.
/// SS14's EMP is a single untiered pulse, so the count collapses vg13's two
/// severity branches into one (vg13 severity-2: <c>rand(0,2)</c>).
/// </summary>
[TestFixture]
[TestOf(typeof(ArcadeEmpPrizeSystem))]
public sealed class ArcadeEmpPrizeTest : GameTest
{
    // A single, distinct prize prototype so spawned prizes are trivially countable.
    private const string Prize = "ToyAi";

    // vg13 severity-2 (light) branch bound the port collapses to.
    private const int MaxPrizesPerPulse = 2;

    /// <summary>Counts entities of the prize prototype currently on the server.</summary>
    private int CountPrizes()
    {
        var count = 0;
        var query = SEntMan.AllEntityQueryEnumerator<MetaDataComponent>();
        while (query.MoveNext(out _, out var meta))
        {
            if (meta.EntityPrototype?.ID == Prize)
                count++;
        }

        return count;
    }

    /// <summary>
    /// Raises an <see cref="EmpPulseEvent"/> on the arcade and returns the populated event,
    /// matching how <see cref="Content.Shared.Emp.SharedEmpSystem.DoEmpEffects"/> dispatches a pulse.
    /// </summary>
    private EmpPulseEvent PulseEmp(EntityUid arcade)
    {
        var ev = new EmpPulseEvent(1000f, false, false, System.TimeSpan.FromSeconds(1), null);
        SEntMan.EventBus.RaiseLocalEvent(arcade, ref ev, true);
        return ev;
    }

    /// <summary>
    /// A stock Space Villain arcade reacts to an EMP: it registers as affected but is never disabled
    /// (vg13's emp_act only dispenses prizes), and dispenses within the vg13 severity-2 bound.
    /// Because the arcade carries the upstream SpaceVillainArcade component, the port reaches every
    /// mapped/vendored cabinet in a normal round without a new prototype.
    /// </summary>
    [Test]
    public async Task EmpPulseDispensesPrizesWithinBound()
    {
        EntityUid arcade = default;
        int before = 0;
        EmpPulseEvent ev = default;

        await Server.WaitPost(() =>
        {
            arcade = SSpawn("SpaceVillainArcade");

            // Single-entry prize pool so every dispensed prize is the countable prototype.
            var arcadeComp = SEntMan.GetComponent<SpaceVillainArcadeComponent>(arcade);
            arcadeComp.PossibleRewards = new List<EntProtoId> { Prize };

            before = CountPrizes();
            ev = PulseEmp(arcade);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(ev.Affected, Is.True, "The arcade should register as affected by the EMP.");
            Assert.That(ev.Disabled, Is.False, "The EMP prize port must not disable the cabinet.");

            var dispensed = CountPrizes() - before;
            Assert.That(dispensed, Is.InRange(0, MaxPrizesPerPulse),
                "An EMP should dispense between 0 and the vg13 severity-2 maximum of prizes.");
        });
    }

    /// <summary>
    /// Repeated EMP pulses keep dispensing within bound and, over many pulses, dispense at least one
    /// prize — proving the dispense path actually runs (not a no-op) while the upper bound holds.
    /// </summary>
    [Test]
    public async Task RepeatedEmpPulsesStayWithinBoundAndDispense()
    {
        EntityUid arcade = default;
        const int pulses = 40;
        var total = 0;

        await Server.WaitPost(() =>
        {
            arcade = SSpawn("SpaceVillainArcade");
            var arcadeComp = SEntMan.GetComponent<SpaceVillainArcadeComponent>(arcade);
            arcadeComp.PossibleRewards = new List<EntProtoId> { Prize };

            for (var i = 0; i < pulses; i++)
            {
                var before = CountPrizes();
                PulseEmp(arcade);
                var dispensed = CountPrizes() - before;

                Assert.That(dispensed, Is.InRange(0, MaxPrizesPerPulse),
                    "Each EMP pulse must dispense within the vg13 severity-2 bound.");
                total += dispensed;
            }
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(total, Is.GreaterThan(0),
                "Over many EMP pulses the arcade should dispense at least one prize.");
        });
    }

    /// <summary>
    /// An arcade with an empty prize pool dispenses nothing and is not marked affected — the port
    /// no-ops cleanly rather than throwing on an empty <c>PossibleRewards</c> list.
    /// </summary>
    [Test]
    public async Task EmptyPrizePoolDispensesNothing()
    {
        EntityUid arcade = default;
        int before = 0;
        EmpPulseEvent ev = default;

        await Server.WaitPost(() =>
        {
            arcade = SSpawn("SpaceVillainArcade");
            var arcadeComp = SEntMan.GetComponent<SpaceVillainArcadeComponent>(arcade);
            arcadeComp.PossibleRewards = new List<EntProtoId>();

            before = CountPrizes();
            ev = PulseEmp(arcade);
        });

        await Server.WaitAssertion(() =>
        {
            Assert.That(ev.Affected, Is.False, "An empty-pool arcade should not register as affected.");
            Assert.That(CountPrizes() - before, Is.EqualTo(0),
                "An arcade with no prize pool should dispense nothing on EMP.");
        });
    }
}

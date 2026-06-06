using Content.Shared._vg.Storage;
using NUnit.Framework;

namespace Content.Tests.Shared._vg.Storage;

/// <summary>
/// Unit tests for the dial-combination safe's tumbler-carry math
/// (<see cref="SharedSafeSystem.AdvanceDial"/>), porting vg13
/// <c>/obj/structure/safe/proc/turn_dial</c> (<c>code/game/objects/structures/safe.dm:124</c>)
/// and its <c>increment</c>/<c>decrement</c> wrap helpers (<c>safe.dm:63-77</c>).
/// </summary>
[TestFixture]
public sealed class SafeDialTest
{
    private const int Notches = 72;

    // Clockwise turning from 0 advances the dial by one notch each step.
    [Test]
    public void ClockwiseStepAdvancesDial()
    {
        int dial = 0, t1 = 40, t2 = 50;
        SharedSafeSystem.AdvanceDial(Notches, clockwise: true, ref dial, ref t1, ref t2);
        Assert.That(dial, Is.EqualTo(1));
        // Dial did not land on a tumbler, so neither moved.
        Assert.That(t1, Is.EqualTo(40));
        Assert.That(t2, Is.EqualTo(50));
    }

    // The dial wraps 71 -> 0 clockwise (vg13 increment). safe.dm:69-77
    [Test]
    public void ClockwiseWrapsPastTop()
    {
        int dial = 71, t1 = 40, t2 = 50;
        SharedSafeSystem.AdvanceDial(Notches, clockwise: true, ref dial, ref t1, ref t2);
        Assert.That(dial, Is.EqualTo(0));
    }

    // The dial wraps 0 -> 71 counter-clockwise (vg13 decrement). safe.dm:63-67
    [Test]
    public void CounterClockwiseWrapsPastBottom()
    {
        int dial = 0, t1 = 40, t2 = 50;
        SharedSafeSystem.AdvanceDial(Notches, clockwise: false, ref dial, ref t1, ref t2);
        Assert.That(dial, Is.EqualTo(71));
    }

    // Landing on tumbler 1 drags it one notch in the turn direction. safe.dm:131-133
    [Test]
    public void DialCarriesTumbler1()
    {
        // Dial at 4 turning clockwise lands on 5 == tumbler1; tumbler1 then advances to 6.
        int dial = 4, t1 = 5, t2 = 30;
        SharedSafeSystem.AdvanceDial(Notches, clockwise: true, ref dial, ref t1, ref t2);
        Assert.That(dial, Is.EqualTo(5));
        Assert.That(t1, Is.EqualTo(6));
        // tumbler1 (6) is not half a turn from tumbler2 (30), so tumbler2 is untouched.
        Assert.That(t2, Is.EqualTo(30));
    }

    // Carrying tumbler 1 to exactly half a turn (36) from tumbler 2 drags tumbler 2 too.
    // safe.dm:134-135
    [Test]
    public void CarryingTumbler1ToHalfTurnDragsTumbler2()
    {
        // Dial lands on tumbler1=35 -> tumbler1 becomes 36; tumbler2=0 sits 36 below, so it
        // is carried to 1.
        int dial = 34, t1 = 35, t2 = 0;
        SharedSafeSystem.AdvanceDial(Notches, clockwise: true, ref dial, ref t1, ref t2);
        Assert.That(t1, Is.EqualTo(36));
        Assert.That(t2, Is.EqualTo(1));
    }

    // A dial that does not land on tumbler 1 never touches either tumbler. safe.dm:131
    [Test]
    public void DialMissesTumblerLeavesThemAlone()
    {
        int dial = 10, t1 = 40, t2 = 4;
        SharedSafeSystem.AdvanceDial(Notches, clockwise: true, ref dial, ref t1, ref t2);
        Assert.That(t1, Is.EqualTo(40));
        Assert.That(t2, Is.EqualTo(4));
    }

    // Once the dial catches tumbler 1 it keeps pushing it ahead every following notch (vg13's
    // dial "chases" the tumbler), so driving a full revolution clockwise from dial 0 sweeps
    // tumbler 1 all the way around to land just ahead of the dial's start. safe.dm:124-135
    [Test]
    public void FullRevolutionChasesTumbler1AroundToOne()
    {
        int dial = 0, t1 = 50, t2 = 10;
        for (var i = 0; i < Notches; i++)
            SharedSafeSystem.AdvanceDial(Notches, clockwise: true, ref dial, ref t1, ref t2);

        Assert.That(dial, Is.EqualTo(0), "dial returns to start after one full turn");
        Assert.That(t1, Is.EqualTo(1), "tumbler 1 is chased a full lap to just past the start");
    }
}

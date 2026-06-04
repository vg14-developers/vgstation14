namespace Content.Server._vg.Power.Generation;

/// <summary>
/// A treadmill generator: crew (or animals) run on it and each step feeds a burst of
/// power into the local power network. Mirrors vg13
/// <c>/obj/machinery/power/treadmill</c> (code/modules/power/treadmill.dm:9).
/// </summary>
/// <remarks>
/// vg13 model: each bump adds
/// <c>DEFAULT_BUMP_ENERGY * power_efficiency * runner.treadmill_speed * sportiness</c>
/// (x5 on HULK) to <c>count_power</c> (treadmill.dm:72-78); every SSpower tick (2 s)
/// <c>process()</c> publishes that to the powernet via <c>add_avail</c> and resets the
/// counter (treadmill.dm:57-60). Each bump also burns <c>HUNGER_FACTOR*2</c> nutrition;
/// an out-of-food runner gets the "exhausted" message and generates nothing
/// (treadmill.dm:67-69, thermoregulation.dm:11-28).
///
/// SS14 model: each step adds <see cref="StepEnergy"/> watts (scaled by efficiency) to
/// the <see cref="Content.Server.Power.Components.PowerSupplierComponent"/>'s supply,
/// which then decays toward zero over <see cref="ResetInterval"/> seconds — the
/// continuous-supply equivalent of vg13's bank-and-reset cycle.
/// </remarks>
[RegisterComponent]
public sealed partial class TreadmillComponent : Component
{
    /// <summary>
    /// Watts contributed to the supply by a single step at efficiency 1, before the
    /// runner's speed/sportiness multipliers. vg13's <c>DEFAULT_BUMP_ENERGY</c> is 400 W
    /// published per 2 s SSpower tick (treadmill.dm:7,72); halved to 200 W for SS14's
    /// per-second power supplier (2 s tick -> per-second is /2).
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float StepEnergy = 200f;

    /// <summary>
    /// Multiplier on generated power from installed parts. vg13 <c>power_efficiency</c> is
    /// capacitor-rating / 4, giving 1, 2, or 3 for tier 1/2/3 capacitors
    /// (treadmill.dm:46-51). Defaults to the tier-1 value of 1.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float PowerEfficiency = 1f;

    /// <summary>
    /// Nutrition consumed per step. vg13 burns <c>HUNGER_FACTOR*2 = 0.15*2 = 0.3</c> per
    /// bump (treadmill.dm:68, setup.dm:119). A runner with too little nutrition to cover
    /// this gets the exhausted message and generates no power.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float HungerCost = 0.3f;

    /// <summary>
    /// Seconds over which one step's banked power decays back to zero. Matches vg13's
    /// 2 s SSpower reset window (subsystem/power.dm: <c>wait = 2 SECONDS</c>), so a runner
    /// who stops moving stops supplying power within one window.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float ResetInterval = 2f;

    /// <summary>
    /// Cap on the banked supply so a very fast runner cannot ramp the supplier without
    /// bound. Defaults to the energy of ten base steps.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float MaxBankedPower = 2000f;

    /// <summary>
    /// Watts produced during the last completed reset window, shown on examine. Mirrors
    /// vg13's <c>tick_power</c> "produced [tick_power] watts" examine line
    /// (treadmill.dm:53-55).
    /// </summary>
    [ViewVariables]
    public float LastWindowPower;

    /// <summary>
    /// Running total of watts banked since the last window boundary.
    /// </summary>
    [ViewVariables]
    public float WindowAccumulator;

    /// <summary>
    /// Seconds elapsed in the current reset window.
    /// </summary>
    [ViewVariables]
    public float WindowTimer;
}

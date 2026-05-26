namespace Content.Server._VG.Chemistry;

/// <summary>
/// Tracks an energy pool for a chemical dispenser that gates each dispense and
/// recharges over time while the machine is powered.
/// Also stores the emagged flag that unlocks all reagents.
/// </summary>
[RegisterComponent]
public sealed partial class VGChemDispenserEnergyComponent : Component
{
    /// <summary>
    /// Current energy level.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float Energy = 50f;

    /// <summary>
    /// Maximum energy capacity.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float MaxEnergy = 50f;

    /// <summary>
    /// Energy regenerated per second while powered.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float RechargeRate = 2f;

    /// <summary>
    /// Energy cost per dispense action.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float DispenseCost = 1f;

    /// <summary>
    /// Whether this dispenser has been emagged, unlocking all reagents.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public bool Emagged = false;

    /// <summary>
    /// Accumulator for fractional recharge between ticks.
    /// </summary>
    [ViewVariables]
    public float RechargeAccumulator = 0f;
}

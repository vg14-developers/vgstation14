using Robust.Shared.GameStates;

namespace Content.Shared._VG.Chemistry;

/// <summary>
/// Tracks an energy pool for a chemical dispenser that gates each dispense and
/// recharges over time while the machine is powered.
/// Also stores the emagged flag that unlocks all reagents.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ChemDispenserEnergyComponent : Component
{
    /// <summary>
    /// Current energy level. Starts empty (vg13 parity — dispensers spawn at 0 and
    /// must charge before first use).
    /// </summary>
    [DataField, AutoNetworkedField]
    [ViewVariables(VVAccess.ReadWrite)]
    public float Energy = 0f;

    /// <summary>
    /// Maximum energy capacity.
    /// </summary>
    [DataField, AutoNetworkedField]
    [ViewVariables(VVAccess.ReadWrite)]
    public float MaxEnergy = 50f;

    /// <summary>
    /// Energy added each recharge cycle.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float RechargeAmount = 1f;

    /// <summary>
    /// Seconds between recharge cycles. Defaults give a 0→50 charge time of 5
    /// minutes (50 × 6 s = 300 s). vg13 uses 2-per-34s on parts-upgradeable
    /// machines; SS14 lacks part upgrades yet, so the rate is tuned for play feel
    /// instead of strict mechanism parity.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float RechargeIntervalSeconds = 6f;

    /// <summary>
    /// Number of reagent units dispensed per 1 unit of energy. vg13 parity:
    /// <c>energy * 10</c> determines how many reagent units a click can dispense.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float UnitsPerEnergy = 10f;

    /// <summary>
    /// Whether this dispenser has been emagged, unlocking all reagents.
    /// </summary>
    [DataField, AutoNetworkedField]
    [ViewVariables(VVAccess.ReadWrite)]
    public bool Emagged = false;

    /// <summary>
    /// Accumulator for wall-clock seconds since the last recharge. Server-only.
    /// </summary>
    [ViewVariables]
    public float RechargeAccumulator = 0f;
}

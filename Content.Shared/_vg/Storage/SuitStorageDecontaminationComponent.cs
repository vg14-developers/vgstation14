using Content.Shared.Damage;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Storage;

/// <summary>
/// Adds the suit storage unit's UV decontamination cycle to an entity-storage
/// locker. Mirrors vg13 <c>/obj/machinery/suit_storage_unit/proc/start_UV</c>
/// (<c>code/game/machinery/suit_storage_unit.dm:480</c>; intensity toggle at
/// <c>:358</c>).
///
/// The cycle runs while the unit is closed: at the low (185nm) intensity it
/// decontaminates the stored gear (vg13 <c>clean_blood()</c> + <c>decontaminate()</c>,
/// the SS14 analog being a forensics wipe); cranked to the super (15nm) intensity
/// it instead incinerates everything inside. Either way a biological occupant trapped
/// inside is burned every tick.
/// </summary>
[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class SuitStorageDecontaminationComponent : Component
{
    /// <summary>
    /// Total real-time length of one cycle. vg13 runs <c>for(i=0;i&lt;4;i++) sleep(50)</c>
    /// — 4 ticks of 5 s — for 20 s total (<c>suit_storage_unit.dm:600-602</c>).
    /// </summary>
    [DataField]
    public TimeSpan CycleDuration = TimeSpan.FromSeconds(20);

    /// <summary>
    /// How many burn ticks land on a trapped occupant over the cycle. vg13 burns once
    /// per <c>sleep(50)</c> iteration, 4 times (<c>suit_storage_unit.dm:498-510</c>).
    /// </summary>
    [DataField]
    public int OccupantBurnTicks = 4;

    /// <summary>
    /// Per-tick burn damage to a trapped occupant at the low (185nm) intensity.
    /// vg13 <c>rand(6,10)</c> (<c>suit_storage_unit.dm:507</c>).
    /// </summary>
    [DataField]
    public int OccupantBurnMin = 6;

    /// <summary>
    /// Upper bound of the low-intensity per-tick occupant burn.
    /// vg13 <c>rand(6,10)</c> (<c>suit_storage_unit.dm:507</c>).
    /// </summary>
    [DataField]
    public int OccupantBurnMax = 10;

    /// <summary>
    /// Per-tick burn damage to a trapped occupant at the super (15nm) intensity.
    /// vg13 <c>rand(28,35)</c> (<c>suit_storage_unit.dm:502</c>).
    /// </summary>
    [DataField]
    public int SuperOccupantBurnMin = 28;

    /// <summary>
    /// Upper bound of the super-intensity per-tick occupant burn.
    /// vg13 <c>rand(28,35)</c> (<c>suit_storage_unit.dm:502</c>).
    /// </summary>
    [DataField]
    public int SuperOccupantBurnMax = 35;

    /// <summary>
    /// Damage applied to a trapped occupant per burn tick, scaled by the rolled burn
    /// amount. vg13 <c>take_organ_damage(0, burndamage)</c> deals burn
    /// (<c>:503</c>/<c>:508</c>).
    /// </summary>
    [DataField]
    public DamageSpecifier BurnDamage = new();

    /// <summary>
    /// True when the intensity dial is cranked to "15nm" (super-UV). vg13 toggles this
    /// behind the open maintenance panel (<c>toggleUV</c>, <c>suit_storage_unit.dm:358</c>);
    /// when set, the cycle destroys the contents and burns harder.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SuperUv;

    /// <summary>
    /// When the in-progress cycle finishes, or null if idle. Set server-side; networked
    /// so the client can show the running state.
    /// </summary>
    [DataField, AutoNetworkedField]
    public TimeSpan? CycleEndsAt;

    /// <summary>Server-side accumulator scheduling the next occupant burn tick.</summary>
    [ViewVariables]
    public TimeSpan NextBurnAt;

    /// <summary>Server-side count of burn ticks already applied this cycle.</summary>
    [ViewVariables]
    public int BurnTicksDone;
}

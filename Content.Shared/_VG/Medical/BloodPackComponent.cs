using Robust.Shared.GameStates;

namespace Content.Shared._VG.Medical;

/// <summary>
/// Marks an entity as a blood pack, carrying a blood-type label and a puncture hole counter.
/// Mirrors vg13 /obj/item/weapon/reagent_containers/blood.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class BloodPackComponent : Component
{
    /// <summary>
    /// Blood type displayed on examine (e.g. "A+", "B-", "O+", "AB+", etc.).
    /// An empty string means the blood type is unknown / unlabelled.
    /// </summary>
    [DataField]
    public string BloodType = string.Empty;

    /// <summary>
    /// Number of holes punctured in this pack (each hole drains 10u per world tick).
    /// Mirrors vg13 <c>var/holes</c>.
    /// </summary>
    [DataField]
    public int Holes;

    /// <summary>
    /// When true the pack has been slashed or fully drained through holes and is non-functional.
    /// Mirrors vg13 <c>var/cut</c>.
    /// </summary>
    [DataField]
    public bool Cut;
}

/// <summary>
/// Marker component — allows insertion into an IV-drip machine.
/// Mirrors vg13 <c>/obj/item/weapon/reagent_containers/blood/proc/fits_in_iv_drip</c>.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class FitsInIVDripComponent : Component { }

/// <summary>
/// Raised on a blood pack entity when it is punctured.
/// </summary>
public sealed class BloodPackHoledEvent : EntityEventArgs
{
    /// <summary>How many new holes were added (usually 1).</summary>
    public int NewHoles;

    public BloodPackHoledEvent(int newHoles = 1)
    {
        NewHoles = newHoles;
    }
}

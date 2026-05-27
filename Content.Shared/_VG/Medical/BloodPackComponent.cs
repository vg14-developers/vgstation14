using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._VG.Medical;

/// <summary>
/// Marks an entity as a blood pack, carrying a blood-type label and a puncture hole counter.
/// Mirrors vg13 /obj/item/weapon/reagent_containers/blood.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class BloodPackComponent : Component
{
    /// <summary>
    /// Blood type displayed on examine (e.g. "A+", "B-", "O+", "AB+", etc.).
    /// An empty string means the blood type is unknown / unlabelled.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string BloodType = string.Empty;

    /// <summary>
    /// Number of holes punctured in this pack (each hole drains 10u per world tick).
    /// Mirrors vg13 <c>var/holes</c>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Holes;

    /// <summary>
    /// When true the pack has been slashed or fully drained through holes and is non-functional.
    /// Mirrors vg13 <c>var/cut</c>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool Cut;

    /// <summary>
    /// Played when the pack is ripped open with a sharp item in combat mode.
    /// </summary>
    [DataField]
    public SoundSpecifier? RipSound = new SoundPathSpecifier("/Audio/Effects/packetrip.ogg");

    /// <summary>
    /// Played when the pack is punctured with a sharp item outside combat mode.
    /// </summary>
    [DataField]
    public SoundSpecifier? PokeSound = new SoundPathSpecifier("/Audio/Weapons/pierce.ogg");

    /// <summary>
    /// Probability (0..1) that a syringe injection or draw punctures a fresh hole in the pack.
    /// </summary>
    [DataField]
    public float HoleChancePerSyringeUse = 0.05f;
}

/// <summary>
/// Appearance keys used by the blood pack visualizer.
/// </summary>
[Serializable, NetSerializable]
public enum BloodPackVisuals : byte
{
    /// <summary>Bool — true when the pack has been ripped/cut open.</summary>
    Cut,
}

/// <summary>
/// Sprite layer keys used by the blood pack base + fill visualization.
/// </summary>
[Serializable, NetSerializable]
public enum BloodPackLayers : byte
{
    Base,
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

using Content.Shared.FixedPoint;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Tools;

/// <summary>
/// A hand tool that sprays silicate to repair damaged windows.
/// Mirrors vg13 <c>/obj/item/device/silicate_sprayer</c>
/// (code/game/objects/items/devices/silicate sprayer.dm:10). Each spray spends
/// silicate from its internal reservoir to heal window damage; the tank refills it.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
[AutoGenerateComponentState]
public sealed partial class SilicateSprayerComponent : Component
{
    /// <summary>
    /// Name of the internal silicate solution. Mirrors vg13's <c>reagents</c> holder.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Solution = "silicate";

    /// <summary>
    /// The reagent this sprayer consumes to repair windows.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Reagent = "Silicate";

    /// <summary>
    /// Units of silicate consumed to repair one point of window damage.
    /// Mirrors vg13 <c>#define SILICATE_PER_DAMAGE 0.05</c> (silicate sprayer.dm:4).
    /// </summary>
    [DataField, AutoNetworkedField]
    public FixedPoint2 SilicatePerDamage = FixedPoint2.New(0.05);

    /// <summary>
    /// Played on a successful repair. Mirrors vg13's <c>'sound/effects/refill.ogg'</c>
    /// played in <c>/obj/structure/window/silicate_act</c> (window.dm:166).
    /// </summary>
    [DataField]
    public SoundSpecifier? SpraySound = new SoundPathSpecifier("/Audio/Effects/refill.ogg");
}

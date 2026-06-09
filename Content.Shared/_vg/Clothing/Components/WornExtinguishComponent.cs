namespace Content.Shared._vg.Clothing.Components;

/// <summary>
/// When worn, gives a per-fire-tick chance to extinguish the wearer while they are on fire.
/// Ports vg13's <c>extinguishingProb</c> on space blankets
/// (code/modules/clothing/suits/miscellaneous.dm:899, vg13_sha
/// 8f05182163946c4133aa829e5e4ea96c1abc3d37).
/// </summary>
/// <remarks>
/// vg13 rolls <c>extinguishingProb</c> in <c>/obj/item/clothing/attack()</c>
/// (code/modules/clothing/clothing.dm:606) when a HELP-intent actor pats an
/// on-fire human with a CANEXTINGUISH item. This component instead provides a
/// passive "self-extinguish while worn" behaviour, hooking the per-second
/// worn-clothing fire relay (<c>GetFireProtectionEvent</c>) rather than the
/// active item-on-mob attack.
/// </remarks>
[RegisterComponent]
public sealed partial class WornExtinguishComponent : Component
{
    /// <summary>
    /// Chance, per Flammable update tick (1 s in SS14), to extinguish the wearer
    /// while they are on fire. vg13 value: extinguishingProb = 70 (0.70).
    /// </summary>
    [DataField]
    public float Probability = 0.70f;
}

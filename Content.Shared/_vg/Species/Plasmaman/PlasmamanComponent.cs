using Robust.Shared.GameStates;

namespace Content.Shared._vg.Species.Plasmaman;

/// <summary>
/// Marks a mob as a plasmaman: a being of solid plasma that bursts into flame
/// when exposed to an oxygen atmosphere unless sealed inside a containment suit
/// and helmet. Mirrors vg13 <c>/datum/species/plasmaman/handle_environment</c>
/// (code/modules/mob/living/carbon/human/species/plasmaman.dm:58).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PlasmamanComponent : Component
{
    /// <summary>
    /// Lowest fraction of the surrounding atmosphere that may be oxygen before
    /// the plasmaman ignites. vg13 <c>OXYCONCEN_PLASMEN_IGNITION</c> = 0.01
    /// (code/modules/mob/living/carbon/human/life.dm:6) — 1% is all it takes.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float OxygenIgnitionFraction = 0.01f;

    /// <summary>
    /// Fire stacks applied when the plasmaman ignites from atmospheric oxygen,
    /// matching the human ignite default so the mob actually catches fire.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadWrite)]
    public float IgnitionFireStacks = 2f;
}

using Robust.Shared.GameStates;

namespace Content.Shared._vg.Species.Plasmaman;

/// <summary>
/// Marks a clothing item (the plasmaman suit or helmet) as capable of sealing a
/// plasmaman away from the surrounding atmosphere. A plasmaman only avoids
/// igniting in oxygen while both an outer-clothing and a head item carrying this
/// component are worn. Mirrors vg13's <c>CONTAINPLASMAMAN</c> clothing flag
/// (__DEFINES/clothing.dm:16), checked in
/// <c>/datum/species/plasmaman/handle_environment</c>
/// (code/modules/mob/living/carbon/human/species/plasmaman.dm:61).
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class PlasmamanContainmentComponent : Component
{
}

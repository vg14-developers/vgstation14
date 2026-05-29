using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._VG.Disposal;

/// <summary>
/// Marks an entity as a disposal outlet: a floor grate that ejects items
/// arriving through the disposal pipe network.
/// Mirrors vg13 /obj/structure/disposaloutlet.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class DisposalOutletComponent : Component
{
    /// <summary>
    /// Played when a holder finishes traversal at this outlet and ejects its contents.
    /// Defaults to vgstation13's disposal outlet eject cue (see
    /// Resources/Audio/_VG/Machines/attributions.yml).
    /// </summary>
    [DataField]
    public SoundSpecifier? EjectSound = new SoundPathSpecifier("/Audio/_VG/Machines/disposal_eject.ogg");
}

using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._vg.Disposal;

/// <summary>
/// Marks an entity as a disposal outlet: a floor grate that sits on a disposal trunk and
/// ejects items arriving through the pipe network out along its own facing direction.
/// Mirrors vg13 /obj/structure/disposaloutlet. When a holder reaches the trunk, the outlet
/// catches the contents, plays its grate-open animation, then throws them out a short moment
/// later (vg13 flick("outlet-open") → sleep → throw_at).
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class DisposalOutletComponent : Component
{
    /// <summary>
    /// Played when a holder arrives and the outlet begins ejecting its contents.
    /// Defaults to vgstation13's disposal outlet eject cue (see
    /// Resources/Audio/_vg/Machines/attributions.yml).
    /// </summary>
    [DataField]
    public SoundSpecifier? EjectSound = new SoundPathSpecifier("/Audio/_vg/Machines/disposal_eject.ogg");

    /// <summary>
    /// How long the outlet holds caught contents — playing the grate-open animation — before
    /// throwing them out. Mirrors vg13's <c>flick("outlet-open")</c> + <c>sleep(20)</c>, so
    /// the animation plays first and the contents are expelled shortly after.
    /// </summary>
    [DataField]
    public TimeSpan ExpelDelay = TimeSpan.FromSeconds(2);

    /// <summary>
    /// How far, in tiles, expelled contents are tossed out the outlet's face. Mirrors vg13's
    /// <c>throw_at(target, 3, 1)</c> — a short lob that settles just outside the outlet. The
    /// throw is friction-compensated (see <see cref="DisposalOutletSystem"/>) so contents come
    /// to rest at about this distance instead of rocketing across the room at full speed and
    /// ricocheting off nearby walls back behind the outlet.
    /// </summary>
    [DataField]
    public float ThrowDistance = 3f;

    /// <summary>
    /// Base throw speed. Kept gentle: friction compensation reduces the launch speed so the
    /// toss lands at <see cref="ThrowDistance"/> rather than sliding on (vg13's throw was
    /// speed 1, a soft lob).
    /// </summary>
    [DataField]
    public float ThrowSpeed = 5f;

    /// <summary>
    /// Game time at which the caught batch is thrown out, or <see cref="TimeSpan.Zero"/> when
    /// nothing is pending. Set when the outlet catches an arriving holder.
    /// </summary>
    [ViewVariables]
    public TimeSpan PendingExpelAt = TimeSpan.Zero;
}

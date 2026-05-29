using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;

namespace Content.Shared._VG.Disposal;

/// <summary>
/// Marks an entity as a disposal inlet: a floor grate that pulls items and mobs
/// stepping onto it directly into the connected disposal pipe network.
/// Mirrors vg13 /obj/structure/disposalpipe/trunk + inlet wrapper.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class DisposalInletComponent : Component
{
    /// <summary>
    /// Played on the inlet when an entity is pulled in. Defaults to vgstation13's
    /// disposal intake cue (see Resources/Audio/_VG/Machines/attributions.yml).
    /// </summary>
    [DataField]
    public SoundSpecifier? IntakeSound = new SoundPathSpecifier("/Audio/_VG/Machines/disposal_intake.ogg");

    /// <summary>
    /// Only entities matching this whitelist may be pulled in (null = no filter).
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>
    /// Entities matching this blacklist will never be pulled in.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// Minimum delay between consecutive intakes. Prevents the inlet from
    /// rapid-firing into a misconfigured / disconnected trunk.
    /// </summary>
    [DataField]
    public TimeSpan IntakeCooldown = TimeSpan.FromSeconds(0.25);

    /// <summary>
    /// Routing tags stamped onto every <see cref="Content.Server.Disposal.Unit.DisposalHolderComponent"/>
    /// the inlet feeds into the network. Lets mappers tie an inlet to a specific
    /// downstream destination via a tag-matching <c>DisposalRouter</c> without
    /// needing a <c>DisposalTagger</c> downstream.
    /// </summary>
    [DataField]
    public HashSet<string> Tags = new();

    /// <summary>
    /// Earliest game time at which the next intake may occur.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextIntake = TimeSpan.Zero;
}

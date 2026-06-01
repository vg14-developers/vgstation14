using Content.Shared.Whitelist;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._vg.Disposal;

/// <summary>
/// Marks an entity as a disposal inlet: a dense grate that takes in items and mobs
/// that walk, are thrown, or are conveyed into it, holds them briefly, then flushes
/// the batch into the connected disposal pipe network. Mirrors vg13's delivery chute
/// (receive_atom → doFlushIn countdown → flush) sitting over a trunk.
/// </summary>
[RegisterComponent]
[NetworkedComponent]
public sealed partial class DisposalInletComponent : Component
{
    /// <summary>
    /// The disposal holder prototype spawned to carry a flushed batch into the pipe network.
    /// Mirrors <c>DisposalUnitComponent.HolderPrototypeId</c> — the inlet is its own machine,
    /// not a disposal unit, so it carries its own (the trunk's <c>DisposalEntryComponent</c> no
    /// longer holds it after upstream's disposals refactor).
    /// </summary>
    [DataField]
    public EntProtoId HolderPrototypeId = "DisposalHolder";

    /// <summary>
    /// Played on the inlet when a held batch is flushed into the pipes. Defaults to
    /// vgstation13's disposal intake cue (see Resources/Audio/_vg/Machines/attributions.yml).
    /// </summary>
    [DataField]
    public SoundSpecifier? IntakeSound = new SoundPathSpecifier("/Audio/_vg/Machines/disposal_intake.ogg");

    /// <summary>
    /// Only entities matching this whitelist may be taken in (null = no filter).
    /// </summary>
    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>
    /// Entities matching this blacklist will never be taken in.
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    /// <summary>
    /// How long the inlet holds an entity before flushing it into the pipes. Each new
    /// entity taken in resets this delay, so a burst arriving close together flushes as
    /// one batch. Mirrors vg13's <c>doFlushIn = 5</c> (reset on every receive_atom).
    /// </summary>
    [DataField]
    public TimeSpan ChargeDelay = TimeSpan.FromSeconds(1);

    /// <summary>
    /// How long the flush animation runs before the held batch is actually committed to
    /// the pipe network. The grate flick plays for this long first (vg13 sleeps ~1.5s in
    /// flush()); matched to the <c>intake-closing</c> RSI animation length.
    /// </summary>
    [DataField]
    public TimeSpan FlushAnimationTime = TimeSpan.FromSeconds(1.2);

    /// <summary>
    /// If this many entities pile up while charging, flush immediately instead of waiting
    /// out <see cref="ChargeDelay"/>. Mirrors vg13's <c>num_contents >= 50</c> early flush.
    /// </summary>
    [DataField]
    public int MaxHeld = 50;

    /// <summary>
    /// Routing tags stamped onto every <see cref="Content.Shared.Disposal.Unit.DisposalHolderComponent"/>
    /// the inlet feeds into the network. Lets mappers tie an inlet to a specific
    /// downstream destination via a tag-matching <c>DisposalRouter</c> without
    /// needing a <c>DisposalTagger</c> downstream.
    /// </summary>
    [DataField]
    public HashSet<string> Tags = new();

    /// <summary>
    /// Game time at which the held batch should begin flushing, or
    /// <see cref="TimeSpan.Zero"/> when nothing is charging. Set/extended on each intake.
    /// </summary>
    [ViewVariables]
    public TimeSpan FlushAt = TimeSpan.Zero;

    /// <summary>
    /// Game time at which the running flush animation completes and the held batch is
    /// committed to the pipes, or <see cref="TimeSpan.Zero"/> when not mid-flush.
    /// </summary>
    [ViewVariables]
    public TimeSpan FlushFinishAt = TimeSpan.Zero;
}

using Content.Shared.Disposal.Unit;

namespace Content.Server.Disposal.Unit;

/// <summary>
/// Raised on each entity anchored on the tile where a disposal holder is about to exit the
/// pipe network (see <see cref="Content.Server.Disposal.Holder.DisposalHolderSystem.Exit"/>), giving a co-located
/// receiver — e.g. a _vg disposal outlet — the chance to claim the holder's contents and
/// eject them itself (with its own animation and direction) instead of the default behaviour
/// of throwing everything along the holder's travel direction.
///
/// A handler claims by moving the holder's contained entities out of
/// <see cref="DisposalHolderComponent.Container"/> (typically into its own buffer) and setting
/// <see cref="Claimed"/>. Exit then only applies the default throw to whatever is
/// left behind, so a full claim suppresses it entirely.
/// </summary>
[ByRefEvent]
public record struct DisposalHolderEjectClaimEvent(EntityUid Holder, DisposalHolderComponent HolderComp)
{
    /// <summary>Set true once a receiver has taken responsibility for the holder's contents.</summary>
    public bool Claimed;
}

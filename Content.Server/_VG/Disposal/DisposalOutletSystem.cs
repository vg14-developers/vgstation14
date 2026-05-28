using Content.Server.Disposal.Tube;
using Content.Shared._VG.Disposal;
using Content.Shared.Disposal.Tube;
using Robust.Shared.Audio.Systems;

namespace Content.Server._VG.Disposal;

/// <summary>
/// Plays the eject sound when a disposal holder finishes traversal at an outlet.
/// The outlet entity carries <see cref="DisposalEntryComponent"/>, so vanilla
/// trunk routing logic (<see cref="DisposalTubeSystem"/>) already returns
/// <see cref="Direction.Invalid"/> for arriving holders, which the
/// <see cref="Content.Server.Disposal.Unit.DisposableSystem"/> resolves by
/// throwing contents out along the holder's previous direction.
/// </summary>
public sealed partial class DisposalOutletSystem : EntitySystem
{
    [Dependency] private SharedAudioSystem _audio = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DisposalOutletComponent, GetDisposalsNextDirectionEvent>(OnGetNextDirection);
    }

    private void OnGetNextDirection(EntityUid uid, DisposalOutletComponent comp, ref GetDisposalsNextDirectionEvent args)
    {
        // The vanilla DisposalEntry handler runs first and sets Next = Invalid
        // when a holder arrives from upstream. We only play the eject sound on
        // those arrival events, not on holders that originate at the outlet.
        if (args.Holder.PreviousDirectionFrom == Direction.Invalid)
            return;

        _audio.PlayPvs(comp.EjectSound, uid);
    }
}

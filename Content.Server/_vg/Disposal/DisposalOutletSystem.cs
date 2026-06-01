using System.Linq;
using Content.Server.Disposal.Unit;
using Content.Shared._vg.Disposal;
using Content.Shared.Throwing;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server._vg.Disposal;

/// <summary>
/// A disposal outlet: a surface machine that sits on a disposal trunk (vg13
/// /obj/structure/disposaloutlet over a disposalpipe/trunk) and ejects entities arriving
/// through the pipe network. When a holder reaches the trunk and the shared holder system
/// ejects it (<see cref="Content.Server.Disposal.Holder.DisposalHolderSystem.Exit"/>), this
/// system claims the contents
/// (via <see cref="DisposalHolderEjectClaimEvent"/>) into a holding buffer, plays the
/// grate-open animation, and a short moment later throws them out in the outlet's own facing
/// direction — mirroring vg13's <c>flick("outlet-open")</c> → <c>sleep(20)</c> →
/// <c>throw_at</c>, so the animation plays first and the contents are expelled after. The
/// facing is set in-game with the Rotate verb, independent of the trunk's pipe direction.
/// </summary>
public sealed partial class DisposalOutletSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ThrowingSystem _throwing = default!;

    /// <summary>Buffer holding caught entities during the eject animation.</summary>
    public const string HeldContainerId = "disposal_outlet_held";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DisposalOutletComponent, DisposalHolderEjectClaimEvent>(OnEjectClaim);
    }

    /// <summary>
    /// A holder is exiting the network on our tile: take its contents into the holding buffer,
    /// start the grate-open animation, and schedule the throw. Catching the contents (rather
    /// than letting them be thrown immediately) is what lets the animation play first.
    /// </summary>
    private void OnEjectClaim(Entity<DisposalOutletComponent> ent, ref DisposalHolderEjectClaimEvent args)
    {
        var holderContainer = args.HolderComp.Container;
        if (args.Claimed || holderContainer == null)
            return;

        var (uid, comp) = ent;
        var held = _containers.EnsureContainer<Container>(uid, HeldContainerId);

        var caught = false;
        foreach (var entity in holderContainer.ContainedEntities.ToArray())
        {
            if (_containers.Insert(entity, held))
                caught = true;
        }

        if (!caught)
            return;

        args.Claimed = true;

        // First catch of a batch starts the animation + eject timer; anything that arrives
        // while one is already pending rides along when it fires (vg13 batches a holder's
        // contents into one outlet-open).
        if (comp.PendingExpelAt == TimeSpan.Zero)
        {
            comp.PendingExpelAt = _timing.CurTime + comp.ExpelDelay;
            _audio.PlayPvs(comp.EjectSound, uid);
            // Fire the client-side grate flick (outlet-open).
            _appearance.SetData(uid, DisposalInletOutletVisuals.LastActivation, _timing.CurTime);
        }
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<DisposalOutletComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.PendingExpelAt == TimeSpan.Zero || now < comp.PendingExpelAt)
                continue;

            Expel((uid, comp));
        }
    }

    /// <summary>
    /// Throws the caught batch out of the outlet along its facing direction. Exposed for tests;
    /// the eject timer drives it from <see cref="Update"/>.
    /// </summary>
    public void Expel(Entity<DisposalOutletComponent> outlet)
    {
        var (uid, comp) = outlet;
        comp.PendingExpelAt = TimeSpan.Zero;

        if (!_containers.TryGetContainer(uid, HeldContainerId, out var held) || held.ContainedEntities.Count == 0)
            return;

        var xform = Transform(uid);

        // Eject along the outlet's own facing (vg13 throws toward the outlet's dir), accounting
        // for any grid rotation — same convention DisposalHolderSystem.Exit throws with.
        var angle = xform.LocalRotation.GetCardinalDir().ToAngle();
        if (TryComp<TransformComponent>(xform.GridUid, out var gridXform))
            angle += _transform.GetWorldRotation(gridXform);
        // A short lob out the outlet's face (vg13 throw_at(target, 3, 1)): the direction vector
        // is ThrowDistance tiles long and compensateFriction scales the launch speed so the
        // contents come to rest at about that distance. Without this they'd fly out at full
        // baseThrowSpeed and keep sliding — ricocheting off a nearby wall and ending up behind
        // the outlet, which reads as "expelled out the wrong end".
        var throwVec = angle.ToWorldVec() * comp.ThrowDistance;

        foreach (var entity in held.ContainedEntities.ToArray())
        {
            _containers.Remove((entity, null, null), held, reparent: false, force: true);

            var entityXform = Transform(entity);
            _transform.AttachToGridOrMap(entity, entityXform);

            // The holder disabled collision when it swallowed these; turn it back on so the
            // thrown item interacts with the world again.
            if (TryComp<PhysicsComponent>(entity, out var phys))
                _physics.SetCanCollide(entity, true, body: phys);

            _throwing.TryThrow(entity, throwVec, baseThrowSpeed: comp.ThrowSpeed, compensateFriction: true);
        }
    }
}

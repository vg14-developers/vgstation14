using System.Linq;
using Content.Server.Atmos.EntitySystems;
using Content.Shared._vg.Disposal;
using Content.Shared.Atmos;
using Content.Shared.Conveyor;
using Content.Shared.Disposal.Holder;
using Content.Shared.Disposal.Tube;
using Content.Shared.Disposal.Unit;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Throwing;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Events;
using Robust.Shared.Timing;

namespace Content.Server._vg.Disposal;

/// <summary>
/// Takes in items and mobs that walk, are thrown, or are conveyed into a
/// <see cref="DisposalInletComponent"/> from its facing (mouth) side, holds them briefly,
/// then plays the flush animation and commits the batch to the disposal pipe network.
/// Mirrors vg13's delivery chute (receive_atom → <c>doFlushIn</c> countdown → flush).
///
/// Like vg13's chute (and the vanilla <c>DisposalUnit</c>), the inlet is NOT a pipe itself:
/// it sits on a separate <see cref="DisposalEntryComponent"/> trunk that handles the pipe
/// connection. On flush the batch is handed to that co-located trunk, which routes it into
/// the pipes in the trunk's own direction. The inlet's facing (<c>LocalRotation</c>, set
/// in-game with the Rotate verb) is only the intake mouth — the side an entity must approach
/// from to be taken in — and is independent of the trunk's pipe direction.
/// </summary>
public sealed partial class DisposalInletSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private SharedDisposalHolderSystem _disposalHolder = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private TransformSystem _transform = default!;

    /// <summary>Container holding entities that are waiting to be flushed.</summary>
    public const string HeldContainerId = "disposal_inlet_held";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DisposalInletComponent, StartCollideEvent>(OnStartCollide);
        SubscribeLocalEvent<DisposalInletComponent, ThrowDoHitEvent>(OnThrowHit);
    }

    private void OnStartCollide(Entity<DisposalInletComponent> ent, ref StartCollideEvent args)
    {
        // Conveyor-delivered entities are taken in regardless of which side they arrive
        // from (vg13 conveyor_act ignores direction); walk-ins must hit the mouth.
        var bypassDirection = HasComp<ConveyedComponent>(args.OtherEntity);
        TryHold(ent, args.OtherEntity, bypassDirection);
    }

    private void OnThrowHit(Entity<DisposalInletComponent> ent, ref ThrowDoHitEvent args)
    {
        // A thrown entity that reaches the inlet's hard face: take it in if it came at
        // the mouth, matching the walk-in rule (vg13 Bumped applies the same check).
        TryHold(ent, args.Thrown);
    }

    /// <summary>
    /// Takes <paramref name="entity"/> into the inlet's holding buffer and (re)starts the
    /// flush charge. Returns true if the entity is now held. Walk-ins/throws must approach
    /// from the mouth (see <see cref="ApproachingFromMouth"/>); pass
    /// <paramref name="bypassDirection"/> for conveyor delivery, which ignores direction.
    /// </summary>
    public bool TryHold(Entity<DisposalInletComponent> inlet, EntityUid entity, bool bypassDirection = false)
    {
        var (uid, comp) = inlet;

        if (Terminating(entity) || Deleted(entity))
            return false;

        var xform = Transform(uid);
        if (!xform.Anchored)
            return false;

        // Mirror DisposalUnit's predicate so any entity a player could throw into
        // a vanilla bin can also be taken in by an inlet.
        if (!HasComp<ItemComponent>(entity) && !HasComp<MobStateComponent>(entity))
            return false;

        if (_whitelist.IsWhitelistFail(comp.Whitelist, entity))
            return false;
        if (_whitelist.IsWhitelistPass(comp.Blacklist, entity))
            return false;

        if (!bypassDirection && !ApproachingFromMouth(inlet, entity))
            return false;

        var held = _containers.EnsureContainer<Container>(uid, HeldContainerId);
        if (!held.Contains(entity) && !_containers.Insert(entity, held))
            return false;

        // Keep the batch window open. While a flush animation is already running, leave it
        // be — anything added mid-animation rides along when the batch is committed.
        if (comp.FlushFinishAt == TimeSpan.Zero)
            comp.FlushAt = _timing.CurTime + comp.ChargeDelay;

        return true;
    }

    /// <summary>
    /// True when <paramref name="entity"/> sits on the inlet's mouth — the side the inlet
    /// faces (<c>LocalRotation</c>), i.e. it walked or was thrown into the open face. Mirrors
    /// vg13's <c>dir == get_dir(src, AM)</c>: an entity is taken in only when it is on the
    /// chute's facing side. Compared on cardinal directions so tile-locked movement jitter
    /// near an axis still counts.
    /// </summary>
    private bool ApproachingFromMouth(Entity<DisposalInletComponent> inlet, EntityUid entity)
    {
        var xform = Transform(inlet);
        var delta = _transform.GetWorldPosition(entity) - _transform.GetWorldPosition(xform);

        // Dead-centre overlap gives no meaningful approach direction.
        if (delta.LengthSquared() < 0.0001f)
            return false;

        var approach = Angle.FromWorldVec(delta).GetCardinalDir();
        var mouthDir = _transform.GetWorldRotation(xform).GetCardinalDir();
        return approach == mouthDir;
    }

    public override void Update(float frameTime)
    {
        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<DisposalInletComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            // Flush animation running: commit the batch once it finishes.
            if (comp.FlushFinishAt != TimeSpan.Zero)
            {
                if (now >= comp.FlushFinishAt)
                    CompleteFlush((uid, comp));
                continue;
            }

            // Charging: wait out ChargeDelay (or flush early if the buffer fills up).
            if (comp.FlushAt == TimeSpan.Zero)
                continue;

            if (!_containers.TryGetContainer(uid, HeldContainerId, out var held) || held.ContainedEntities.Count == 0)
            {
                comp.FlushAt = TimeSpan.Zero;
                continue;
            }

            if (now >= comp.FlushAt || held.ContainedEntities.Count >= comp.MaxHeld)
                BeginFlush((uid, comp));
        }
    }

    /// <summary>
    /// Starts the flush: plays the grate flick + intake sound now, and schedules the held
    /// batch to be committed to the pipes once the animation finishes.
    /// </summary>
    private void BeginFlush(Entity<DisposalInletComponent> inlet)
    {
        var (uid, comp) = inlet;
        comp.FlushAt = TimeSpan.Zero;
        comp.FlushFinishAt = _timing.CurTime + comp.FlushAnimationTime;

        _audio.PlayPvs(comp.IntakeSound, uid);

        // Fire the client-side grate flick (intake-closing). A fresh timestamp is
        // all the client needs to play the one-shot animation.
        _appearance.SetData(uid, DisposalInletOutletVisuals.LastActivation, _timing.CurTime);
    }

    /// <summary>
    /// Commits the held batch to the disposal network: finds the trunk the inlet sits on,
    /// packages everything held into a fresh holder spawned at that trunk, and lets the trunk
    /// route it into the pipes (in the trunk's own direction). Returns true if a holder
    /// entered the network. Exposed for tests; the flush cycle drives it from
    /// <see cref="Update"/>.
    /// </summary>
    public bool CompleteFlush(Entity<DisposalInletComponent> inlet)
    {
        var (uid, comp) = inlet;
        comp.FlushAt = TimeSpan.Zero;
        comp.FlushFinishAt = TimeSpan.Zero;

        if (!_containers.TryGetContainer(uid, HeldContainerId, out var held) || held.ContainedEntities.Count == 0)
            return false;

        var xform = Transform(uid);

        // The inlet sits on a trunk (vg13: deliveryChute over a disposalpipe/trunk; SS14: the
        // same tile as a DisposalTrunk). The trunk is the real pipe entry — without one there
        // is nowhere to send the batch, so hand the entities back rather than eating them.
        if (!TryGetTrunk(uid, xform, out var trunkUid, out var trunkTube))
        {
            _containers.EmptyContainer(held);
            return false;
        }

        var trunkXform = Transform(trunkUid);
        var holderUid = Spawn(comp.HolderPrototypeId, _transform.GetMapCoordinates(trunkUid, xform: trunkXform));
        if (!TryComp<DisposalHolderComponent>(holderUid, out var holderComp) || holderComp.Container == null)
        {
            Log.Error($"DisposalInlet {ToPrettyString(uid)} spawned holder prototype '{comp.HolderPrototypeId}' but it has no usable DisposalHolderComponent.");
            Del(holderUid);
            _containers.EmptyContainer(held);
            return false;
        }

        var holder = new Entity<DisposalHolderComponent>(holderUid, holderComp);

        foreach (var entity in held.ContainedEntities.ToArray())
        {
            _containers.Insert(entity, holderComp.Container);
            // Link the entity to the holder (BeingDisposedComponent) the same way the vanilla
            // disposal unit does on flush, so the new shared holder model tracks it correctly.
            _disposalHolder.AttachEntity(holder, entity);
        }

        // Stamp routing tags so downstream DisposalRouter / DisposalSignalRouter
        // entities can see them — without this, every inlet feeds the
        // default (unmatched) path of every router.
        if (comp.Tags.Count > 0)
        {
            foreach (var tag in comp.Tags)
                _disposalHolder.AddTag(holder, tag);
            Dirty(holder);
        }

        // Pull a sample of the surrounding air into the holder so it isn't
        // a vacuum capsule riding through the network (mirrors DisposalUnitSystem.HandleAir).
        var indices = _transform.GetGridTilePositionOrDefault((uid, xform));
        if (_atmos.GetTileMixture(xform.GridUid, xform.MapUid, indices, true) is { Temperature: > 0f } environment)
        {
            var volume = holderComp.Air.Volume;
            var transferMoles = 0.1f * (0.25f * Atmospherics.OneAtmosphere * 1.01f - holderComp.Air.Pressure) * volume / (environment.Temperature * Atmospherics.R);
            if (transferMoles > 0f)
                _atmos.Merge(holderComp.Air, environment.Remove(transferMoles));
        }

        return _disposalHolder.TryEnterTube(holder, (trunkUid, trunkTube));
    }

    /// <summary>
    /// Finds the disposal trunk (a <see cref="DisposalEntryComponent"/> that is also a
    /// <see cref="DisposalTubeComponent"/>) anchored on the same tile as the inlet, mirroring
    /// vg13's <c>trunk = locate() in src.loc</c> and the vanilla disposal unit's entry search.
    /// Returns false if there is no trunk under the inlet. Outputs the trunk's tube component,
    /// which the shared holder system needs to route a holder into the pipes.
    /// </summary>
    private bool TryGetTrunk(EntityUid uid, TransformComponent xform, out EntityUid trunk, out DisposalTubeComponent tube)
    {
        trunk = default;
        tube = default!;

        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return false;

        foreach (var ent in _map.GetLocal(gridUid, grid, xform.Coordinates))
        {
            if (ent == uid)
                continue;

            if (HasComp<DisposalEntryComponent>(ent) && TryComp(ent, out DisposalTubeComponent? tubeComp))
            {
                trunk = ent;
                tube = tubeComp;
                return true;
            }
        }

        return false;
    }
}

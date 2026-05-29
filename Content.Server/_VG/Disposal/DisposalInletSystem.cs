using Content.Server.Atmos.EntitySystems;
using Content.Server.Disposal.Tube;
using Content.Server.Disposal.Unit;
using Content.Shared._VG.Disposal;
using Content.Shared.Atmos;
using Content.Shared.Disposal.Tube;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.StepTrigger.Systems;
using Content.Shared.Whitelist;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Map.Components;
using Robust.Shared.Timing;

namespace Content.Server._VG.Disposal;

/// <summary>
/// Pulls entities stepping on a <see cref="DisposalInletComponent"/> into the disposal pipe network.
/// The inlet entity is itself a tube (carries <see cref="DisposalTubeComponent"/> +
/// <see cref="DisposalEntryComponent"/>), so the spawned holder starts traversal at the inlet
/// and continues in the inlet's forward direction via the standard entry-tube logic.
/// </summary>
public sealed partial class DisposalInletSystem : EntitySystem
{
    [Dependency] private AtmosphereSystem _atmos = default!;
    [Dependency] private DisposableSystem _disposable = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _containers = default!;
    [Dependency] private TransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DisposalInletComponent, StepTriggeredOffEvent>(OnStepTriggered);
    }

    private void OnStepTriggered(EntityUid uid, DisposalInletComponent comp, ref StepTriggeredOffEvent args)
    {
        TryIntake((uid, comp), args.Tripper);
    }

    /// <summary>
    /// Attempts to pull the given entity into the disposal network via this inlet.
    /// Returns true if the entity was inserted into a holder and entered the network.
    /// </summary>
    public bool TryIntake(Entity<DisposalInletComponent> inlet, EntityUid entity)
    {
        var (uid, comp) = inlet;

        if (_timing.CurTime < comp.NextIntake)
            return false;

        if (Terminating(entity) || Deleted(entity))
            return false;

        // Need both tube + entry components on the inlet itself; without these
        // we have no way to spawn a holder or connect to the pipe network.
        if (!HasComp<DisposalTubeComponent>(uid))
            return false;
        if (!TryComp<DisposalEntryComponent>(uid, out var entry))
            return false;

        var xform = Transform(uid);
        if (!xform.Anchored)
            return false;

        // Mirror DisposalUnit's predicate so any entity a player could throw into
        // a vanilla bin can also be sucked in by an inlet.
        if (!HasComp<ItemComponent>(entity) && !HasComp<MobStateComponent>(entity))
            return false;

        if (_whitelist.IsWhitelistFail(comp.Whitelist, entity))
            return false;
        if (_whitelist.IsWhitelistPass(comp.Blacklist, entity))
            return false;

        var holder = Spawn(entry.HolderPrototypeId, _transform.GetMapCoordinates(uid, xform: xform));
        if (!TryComp<DisposalHolderComponent>(holder, out var holderComp))
        {
            Log.Error($"DisposalInlet {ToPrettyString(uid)} spawned holder prototype '{entry.HolderPrototypeId}' but it has no DisposalHolderComponent.");
            Del(holder);
            return false;
        }

        if (!_containers.Insert(entity, holderComp.Container))
        {
            Del(holder);
            return false;
        }

        // Stamp routing tags so downstream DisposalRouter / DisposalSignalRouter
        // entities can see them — without this, every inlet feeds the
        // default (unmatched) path of every router.
        if (comp.Tags.Count > 0)
            holderComp.Tags.UnionWith(comp.Tags);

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

        comp.NextIntake = _timing.CurTime + comp.IntakeCooldown;
        _audio.PlayPvs(comp.IntakeSound, uid);

        // Fire the client-side grate flick (intake-closing). A fresh timestamp is
        // all the client needs to play the one-shot animation.
        _appearance.SetData(uid, DisposalInletOutletVisuals.LastActivation, _timing.CurTime);

        return _disposable.EnterTube(holder, uid, holderComp);
    }
}

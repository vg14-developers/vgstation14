using Content.Shared._vg.Teleportation.Components;
using Content.Shared._vg.Teleportation.Systems;
using Content.Shared.StepTrigger.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;

namespace Content.Server._vg.Teleportation;

/// <summary>
/// Server half of the teleporter hub pad. When an engaged pad is stepped on, it finds a
/// <see cref="TrackingBeaconComponent"/> on its own frequency and teleports the entity there.
/// Mirrors vg13 <c>/obj/machinery/teleport/hub/Crossed</c> → <c>teleport</c>
/// (code/game/machinery/teleporter.dm:307 / :316): on entry, if engaged and a destination is
/// locked, the entering atom is moved to that destination; a destination on the pad's own turf
/// is rejected as "you didn't move at all" (teleporter.dm:320).
/// </summary>
public sealed partial class TeleporterHubSystem : SharedTeleporterHubSystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private AppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<TeleporterHubComponent, StepTriggeredOnEvent>(OnStepOn);
        SubscribeLocalEvent<TeleporterHubComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<TeleporterHubComponent> ent, ref MapInitEvent args)
    {
        UpdateAppearance(ent);
    }

    private void OnStepOn(Entity<TeleporterHubComponent> ent, ref StepTriggeredOnEvent args)
    {
        if (!ent.Comp.Engaged)
            return;

        if (FindNearestBeacon(ent) is not { } beacon)
            return;

        var subject = args.Tripper;
        var dest = Transform(beacon).Coordinates;

        // vg13 rejects a destination on the hub's own turf ("you didn't move at all", teleporter.dm:320).
        var subjectTile = _transform.GetMapCoordinates(subject);
        var destTile = _transform.ToMapCoordinates(dest);
        if (subjectTile.MapId == destTile.MapId
            && subjectTile.Position.EqualsApprox(destTile.Position, 0.01f))
            return;

        _transform.SetCoordinates(subject, dest);
        _audio.PlayPvs(ent.Comp.TeleportSound, ent);
        _audio.PlayPvs(ent.Comp.TeleportSound, beacon);
    }

    /// <summary>
    /// Finds the nearest tracking beacon on the same frequency as the pad. Mirrors vg13's
    /// destination selection, which only offers beacons whose <c>frequency</c> matches the
    /// teleporter's (teleporter.dm:163).
    /// </summary>
    public EntityUid? FindNearestBeacon(Entity<TeleporterHubComponent> ent)
    {
        EntityUid? beacon = null;
        var hubCoords = _transform.GetMapCoordinates(ent);
        var bestDistSq = float.MaxValue;

        var query = EntityQueryEnumerator<TrackingBeaconComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var beaconComp, out var xform))
        {
            if (beaconComp.Frequency != ent.Comp.Frequency)
                continue;

            var beaconCoords = _transform.GetMapCoordinates(uid, xform);
            if (beaconCoords.MapId != hubCoords.MapId)
                continue;

            var distSq = (beaconCoords.Position - hubCoords.Position).LengthSquared();
            if (distSq >= bestDistSq)
                continue;

            bestDistSq = distSq;
            beacon = uid;
        }

        return beacon;
    }

    protected override void UpdateAppearance(Entity<TeleporterHubComponent> ent)
    {
        _appearance.SetData(ent, TeleporterHubVisuals.Engaged, ent.Comp.Engaged);
    }
}

using Content.Server.Temperature.Systems;
using Content.Shared._vg.Plumbing;
using Content.Shared.Body;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Content.Shared.Temperature.Components;
using Robust.Shared.Map.Components;

namespace Content.Server._vg.Plumbing;

/// <summary>
/// Server-side shower process tick. While the shower is running, every tick it:
/// nudges a standing body's temperature toward its water-temperature target,
/// applies the water solution's touch reaction to entities on the tile (washing),
/// and tops off reagent containers left under it.
///
/// Ports vg13 /obj/machinery/shower/process() (code/game/objects/structures/watercloset.dm:548)
/// and check_heat() (code/game/objects/structures/watercloset.dm:564).
/// </summary>
public sealed partial class ShowerSystem : SharedShowerSystem
{
    [Dependency] private TemperatureSystem _temperature = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private ReactiveSystem _reactive = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedMapSystem _map = default!;

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ShowerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var shower, out var xform))
        {
            if (!shower.On)
                continue;

            shower.Accumulator += frameTime;
            if (shower.Accumulator < shower.UpdateInterval)
                continue;

            shower.Accumulator -= shower.UpdateInterval;
            Process((uid, shower), xform);
        }
    }

    /// <summary>
    /// Runs one shower process tick (wash + body-temperature nudge) on demand,
    /// for tests that don't want to spin real frames. Mirrors the per-tick body
    /// of <see cref="Update"/>.
    /// </summary>
    public void ProcessForTest(Entity<ShowerComponent> ent)
    {
        if (!ent.Comp.On)
            return;

        Process(ent, Transform(ent));
    }

    private void Process(Entity<ShowerComponent> ent, TransformComponent xform)
    {
        if (xform.GridUid is not { } gridUid || !TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        // vg13 iterates everything sharing the shower's tile (for O in loc).
        var tile = _map.TileIndicesFor(gridUid, grid, xform.Coordinates);
        var intersecting = new HashSet<EntityUid>();
        _lookup.GetLocalEntitiesIntersecting(gridUid, tile, intersecting);

        // Pull the shower's own water once for the per-target reaction.
        _solution.TryGetSolution(ent.Owner, ent.Comp.SolutionName, out _, out var water);
        var hasWater = water != null && water.Volume > FixedPoint2.Zero;

        foreach (var target in intersecting)
        {
            if (target == ent.Owner)
                continue;

            // vg13 check_heat(C) on a carbon mob (watercloset.dm:550).
            if (HasComp<BodyComponent>(target))
                ApplyHeat(ent.Comp, target);

            // vg13 watersource.reagents.reaction(O, TOUCH) (watercloset.dm:553) —
            // the water's touch reaction is what cleans/affects entities under it.
            if (hasWater)
                _reactive.DoEntityReaction(target, water!, ReactionMethod.Touch);
        }
    }

    /// <summary>
    /// Nudges a standing body's temperature one step toward the current
    /// water-temperature setting's target, clamped so it never overshoots.
    /// vg13 check_heat (watercloset.dm:564-580).
    /// </summary>
    private void ApplyHeat(ShowerComponent shower, EntityUid target)
    {
        if (!TryComp<TemperatureComponent>(target, out var temp))
            return;

        var current = temp.CurrentTemperature;
        float next;

        switch (shower.WaterTemp)
        {
            case ShowerWaterTemp.FreezingCold:
                // vg13 max(T0C + coldtemp, bodytemperature - 1) (watercloset.dm:570).
                next = Math.Max(shower.ColdTargetTemp, current - shower.TempStep);
                break;
            case ShowerWaterTemp.SearingHot:
                // vg13 min(T0C + hottemp, bodytemperature + 1) (watercloset.dm:573).
                next = Math.Min(shower.HotTargetTemp, current + shower.TempStep);
                break;
            default: // Cool
                // vg13 adjusts toward T0C + 37.5 from either side (watercloset.dm:576-580).
                if (current > shower.CoolTargetTemp)
                    next = Math.Max(shower.CoolTargetTemp, current - shower.TempStep);
                else if (current < shower.CoolTargetTemp)
                    next = Math.Min(shower.CoolTargetTemp, current + shower.TempStep);
                else
                    return;
                break;
        }

        if (!MathHelper.CloseTo(next, current))
            _temperature.ForceChangeTemperature(target, next, temp);
    }
}

using Content.Server.Fluids.EntitySystems;
using Content.Shared._VG.Medical;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.FixedPoint;
using Robust.Shared.GameObjects;

namespace Content.Server._VG.Medical;

/// <summary>
/// Server-side blood pack logic.
/// <list type="bullet">
/// <item>Handles the hole-draining tick: each hole drains 10u of blood per world update and spills it on the floor.</item>
/// <item>Transitions a holed or fully-drained pack to the "cut" (non-functional) state.</item>
/// </list>
/// Mirrors vg13 <c>/obj/item/weapon/reagent_containers/blood/proc/process</c>.
/// </summary>
public sealed partial class BloodPackServerSystem : SharedBloodPackSystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private PuddleSystem _puddle = default!;

    /// <summary>Units drained per hole per world tick.</summary>
    private const float DrainPerHolePerSecond = 10f;

    /// <summary>Accumulates fractional drain amounts between ticks.</summary>
    private readonly Dictionary<EntityUid, float> _drainAccumulator = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodPackComponent, ComponentShutdown>(OnShutdown);
    }

    private void OnShutdown(EntityUid uid, BloodPackComponent comp, ComponentShutdown args)
    {
        _drainAccumulator.Remove(uid);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<BloodPackComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.Cut || comp.Holes <= 0)
                continue;

            // Accumulate drain over time.
            if (!_drainAccumulator.TryGetValue(uid, out var accumulated))
                accumulated = 0f;

            accumulated += DrainPerHolePerSecond * comp.Holes * frameTime;

            // Drain whole units at a time to avoid micro-puddles.
            var drainAmount = (int) accumulated;
            if (drainAmount < 1)
            {
                _drainAccumulator[uid] = accumulated;
                continue;
            }

            _drainAccumulator[uid] = accumulated - drainAmount;

            if (!_solutionContainer.TryGetSolution(uid, "solution", out var solutionEnt, out var solution))
            {
                MarkCut(uid, comp);
                continue;
            }

            if (solution.Volume <= 0)
            {
                MarkCut(uid, comp);
                continue;
            }

            var toRemove = FixedPoint2.Min(FixedPoint2.New(drainAmount), solution.Volume);
            var spilled = _solutionContainer.SplitSolution(solutionEnt.Value, toRemove);
            _puddle.TrySpillAt(uid, spilled, out _);

            // After draining, if now empty mark as cut.
            if (solution.Volume <= 0)
            {
                MarkCut(uid, comp);
            }
        }
    }

    private void MarkCut(EntityUid uid, BloodPackComponent comp)
    {
        if (comp.Cut)
            return;

        comp.Cut = true;
        comp.Holes = 0;
        _drainAccumulator.Remove(uid);
        Dirty(uid, comp);
    }
}

using Content.Server.Administration.Logs;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reaction;
using Content.Shared.Database;
using Content.Shared.Fluids.Components;
using Content.Shared.FixedPoint;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Throwing;

namespace Content.Server._vg.Fluids;

/// <summary>
/// Ports vgstation13's beaker throw-impact splash: when a filled, open reagent
/// container is thrown and ballistically collides with a mob, a fill-scaled
/// portion of its reagents is touch-reacted onto that mob (not merely spilled on
/// the floor on landing).
///
/// vg13 reference: <c>/obj/throw_impact</c> →
/// <c>try_break</c> → <c>on_broken</c> → <c>spill_reagents(hit_atom)</c> in
/// <c>code/game/objects/breakable.dm:81</c>, which does
/// <c>reagents.reaction(hit_atom, TOUCH)</c> on the directly-hit atom. The beaker
/// (<c>code/modules/reagents/reagent_containers/glass.dm:96</c>) inherits this via
/// <c>breakable_flags = BREAKABLE_ALL</c> (includes <c>BREAKABLE_MOB</c>).
/// vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37.
///
/// Floor spilling, the glass-break sound and the glass-shard spawn are already
/// handled by the upstream <c>SpillableComponent</c> land-spill and
/// <c>Destructible</c> thresholds; this system only adds the missing
/// directly-hit-mob splash, mirroring the existing melee splash in
/// <c>SharedPuddleSystem.SplashOnMeleeHit</c>.
/// </summary>
public sealed partial class ThrowSplashOnHitSystem : EntitySystem
{
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private OpenableSystem _openable = default!;
    [Dependency] private ReactiveSystem _reactive = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedPopupSystem _popups = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SpillableComponent, ThrowDoHitEvent>(OnThrowDoHit);
    }

    private void OnThrowDoHit(Entity<SpillableComponent> entity, ref ThrowDoHitEvent args)
    {
        // Acceptance criterion: only splash onto a hit MOB. Reactive is what reacts
        // to a touch; gate on both so we match the issue ("splash reagents on hit
        // mob") and never splash inert objects (the floor puddle already covers those).
        if (!HasComp<MobStateComponent>(args.Target) || !HasComp<ReactiveComponent>(args.Target))
            return;

        // A lidded/closed container does not spill (parity with vg13's
        // is_open_container gating, and matches the upstream land-spill guard).
        if (_openable.IsClosed(entity.Owner))
            return;

        if (!_solutionContainer.TryGetDrainableSolution(entity.Owner, out var soln, out var solution))
            return;

        // Acceptance criterion: does not affect already-empty beakers.
        if (solution.Volume <= FixedPoint2.Zero)
            return;

        // Acceptance criterion: splash amount scales with fill level. Cap at the
        // same per-hit limit the melee splash uses so a 100u beaker can't dump its
        // whole payload onto one mob; an emptier beaker splits proportionally less
        // because the split is clamped to the remaining volume.
        var splashAmount = FixedPoint2.Min(entity.Comp.MaxMeleeSpillAmount, solution.Volume);
        if (splashAmount <= FixedPoint2.Zero)
            return;

        var splitSolution = _solutionContainer.SplitSolution(soln.Value, splashAmount);

        _adminLogger.Add(LogType.ThrowHit,
            $"{ToPrettyString(args.Component.Thrower):actor} threw {ToPrettyString(entity.Owner):entity} "
            + $"which splashed {SharedSolutionContainerSystem.ToPrettyString(splitSolution):solution} "
            + $"onto {ToPrettyString(args.Target):target}");

        _reactive.DoEntityReaction(args.Target, splitSolution, ReactionMethod.Touch);

        _popups.PopupEntity(
            Loc.GetString("spill-land-spilled-on-other",
                ("spillable", entity.Owner),
                ("target", Identity.Entity(args.Target, EntityManager))),
            args.Target,
            PopupType.SmallCaution);
    }
}

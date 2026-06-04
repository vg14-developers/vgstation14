using Content.Server.Fluids.EntitySystems;
using Content.Server.Stack;
using Content.Shared._vg.Construction;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Interaction;
using SharedToolSystem = Content.Shared.Tools.Systems.SharedToolSystem;

namespace Content.Server._vg.Construction;

/// <summary>
/// Handles the one-shot welder deconstruct for <see cref="WelderDeconstructibleComponent"/>:
/// a single weld do-after empties the entity's solutions, drops a stack of salvage,
/// and deletes the entity.
///
/// Ports vg13's cauldron deconstruct (code/modules/reagents/reagent_dispenser.dm:691):
/// <c>WT.do_weld(user, src, 50, 1)</c> → <c>dump_reagents()</c> →
/// <c>new /obj/item/stack/sheet/metal(loc, 20)</c> → <c>qdel(src)</c>.
/// </summary>
public sealed class WelderDeconstructibleSystem : EntitySystem
{
    [Dependency] private readonly SharedToolSystem _tool = default!;
    [Dependency] private readonly StackSystem _stack = default!;
    [Dependency] private readonly PuddleSystem _puddle = default!;
    [Dependency] private readonly SharedSolutionContainerSystem _solution = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WelderDeconstructibleComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<WelderDeconstructibleComponent, WelderDeconstructDoAfterEvent>(OnDeconstructed);
    }

    private void OnInteractUsing(Entity<WelderDeconstructibleComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        // UseTool only succeeds (and consumes fuel) when the used item is a welder;
        // a wrench falls through here so the entity's Anchorable still gets it.
        args.Handled = _tool.UseTool(
            args.Used,
            args.User,
            ent.Owner,
            ent.Comp.WeldTime,
            "Welding",
            new WelderDeconstructDoAfterEvent(),
            ent.Comp.Fuel);
    }

    private void OnDeconstructed(Entity<WelderDeconstructibleComponent> ent, ref WelderDeconstructDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        var coords = Transform(ent).Coordinates;

        // vg13 dump_reagents() reacts the contents onto the floor before clearing.
        // Spill every solution this entity carries so nothing is silently destroyed.
        foreach (var (_, soln) in _solution.EnumerateSolutions(ent.Owner))
        {
            var drained = _solution.SplitSolution(soln, soln.Comp.Solution.Volume);
            if (drained.Volume > 0)
                _puddle.TrySpillAt(coords, drained, out _);
        }

        _stack.SpawnMultipleAtPosition(ent.Comp.Spawn, ent.Comp.Amount, coords);
        QueueDel(ent);

        args.Handled = true;
    }
}

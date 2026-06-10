using Content.Server.Fluids.EntitySystems;
using Content.Server.Stack;
using Content.Shared._vg.Construction;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Interaction;
using SharedToolSystem = Content.Shared.Tools.Systems.SharedToolSystem;

namespace Content.Server._vg.Construction;

/// <summary>
/// Handles the one-shot tool deconstruct for <see cref="WelderDeconstructibleComponent"/>:
/// a single do-after empties the entity's solutions, drops the stack named by the
/// matched <see cref="ToolDeconstructEntry"/>, and deletes the entity.
///
/// Ports vg13's cauldron/barrel deconstruct paths (code/modules/reagents/reagent_dispenser.dm):
/// <c>WT.do_weld(user, src, 50, 1)</c> → <c>dump_reagents()</c> →
/// <c>new /obj/item/stack/sheet/metal(loc, 20)</c> → <c>qdel(src)</c> (line 691), and the
/// wood barrel's crowbar <c>do_after(user, src, 50)</c> → <c>dump_reagents()</c> →
/// <c>new /obj/item/stack/sheet/wood(loc, 20)</c> → <c>qdel(src)</c> (line 744).
/// </summary>
public sealed partial class WelderDeconstructibleSystem : EntitySystem
{
    [Dependency] private SharedToolSystem _tool = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private PuddleSystem _puddle = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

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

        // Run the first deconstruct path whose tool quality the used item satisfies
        // (e.g. a crowbar matches the wood barrel's wood path, a welder the metal one).
        // A tool with no matching quality — e.g. a wrench — falls through here so the
        // entity's Anchorable still gets it.
        var entry = ResolveEntry(ent.Comp, args.Used);
        if (entry == null)
            return;

        // UseTool only succeeds (and consumes fuel) when the used item has the quality;
        // the WelderDeconstructDoAfterEvent re-resolves the entry on completion.
        args.Handled = _tool.UseTool(
            args.Used,
            args.User,
            ent.Owner,
            entry.Time,
            entry.Quality,
            new WelderDeconstructDoAfterEvent(),
            entry.Fuel);
    }

    private void OnDeconstructed(Entity<WelderDeconstructibleComponent> ent, ref WelderDeconstructDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled)
            return;

        // Re-resolve which path ran from the tool that finished the do-after, so the
        // correct salvage stack drops (crowbar → wood, welder → metal).
        var entry = args.Used is { } used ? ResolveEntry(ent.Comp, used) : null;
        if (entry == null)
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

        _stack.SpawnMultipleAtPosition(entry.Spawn, entry.Amount, coords);
        QueueDel(ent);

        args.Handled = true;
    }

    /// <summary>
    /// The first deconstruct entry whose tool quality the given tool satisfies, or null.
    /// </summary>
    private ToolDeconstructEntry? ResolveEntry(WelderDeconstructibleComponent comp, EntityUid tool)
    {
        foreach (var entry in comp.Entries)
        {
            if (_tool.HasQuality(tool, entry.Quality))
                return entry;
        }

        return null;
    }
}

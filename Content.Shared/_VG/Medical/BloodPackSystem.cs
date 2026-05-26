using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Examine;

namespace Content.Shared._VG.Medical;

/// <summary>
/// Handles examine output for blood packs: blood-type label at close range,
/// opaque "can't make out contents" message at long range.
/// Mirrors vg13 <c>/obj/item/weapon/reagent_containers/blood/proc/examine</c> and
/// <c>proc/on_reagent_change</c>.
/// </summary>
public abstract partial class SharedBloodPackSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodPackComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<BloodPackComponent, BloodPackHoledEvent>(OnHoled);
    }

    private void OnExamined(Entity<BloodPackComponent> ent, ref ExaminedEvent args)
    {
        // Beyond range 3 → opaque message, no contents revealed.
        if (!args.IsInDetailsRange)
        {
            args.PushMarkup(Loc.GetString("blood-pack-examine-too-far"));
            return;
        }

        var comp = ent.Comp;

        if (comp.Cut)
        {
            args.PushMarkup(Loc.GetString("blood-pack-examine-cut"));
            return;
        }

        // Determine fill level from the solution.
        if (!_solutionContainer.TryGetSolution(ent.Owner, "solution", out _, out var solution))
        {
            args.PushMarkup(Loc.GetString("blood-pack-examine-empty"));
            return;
        }

        if (solution.Volume <= 0)
        {
            args.PushMarkup(Loc.GetString("blood-pack-examine-empty"));
            return;
        }

        // If blood type is unlabelled, show "murky".
        if (string.IsNullOrWhiteSpace(comp.BloodType))
        {
            args.PushMarkup(Loc.GetString("blood-pack-examine-murky"));
            return;
        }

        args.PushMarkup(Loc.GetString("blood-pack-examine-type", ("bloodType", comp.BloodType)));
    }

    private void OnHoled(Entity<BloodPackComponent> ent, ref BloodPackHoledEvent args)
    {
        if (ent.Comp.Cut)
            return;

        ent.Comp.Holes += args.NewHoles;
        Dirty(ent);
    }
}

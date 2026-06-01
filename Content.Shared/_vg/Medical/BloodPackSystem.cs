using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Tools;
using Content.Shared.Tools.Systems;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Shared._vg.Medical;

/// <summary>
/// Handles examine output for blood packs: blood-type label at close range,
/// opaque "can't make out contents" message at long range.
/// Mirrors vg13 <c>/obj/item/weapon/reagent_containers/blood/proc/examine</c> and
/// <c>proc/on_reagent_change</c>.
/// </summary>
public abstract partial class SharedBloodPackSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedToolSystem _tool = default!;

    /// <summary>
    /// Tool quality that counts as "sharp" for poking/ripping a blood pack — the Slicing
    /// quality carried by knives, scalpels, and similar cutting tools.
    /// </summary>
    private static readonly ProtoId<ToolQualityPrototype> SharpToolQuality = "Slicing";

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BloodPackComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<BloodPackComponent, BloodPackHoledEvent>(OnHoled);
        SubscribeLocalEvent<BloodPackComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<BloodPackComponent, AttackedEvent>(OnAttacked);
        SubscribeLocalEvent<BloodPackComponent, MapInitEvent>(OnMapInit);
    }

    private void OnMapInit(Entity<BloodPackComponent> ent, ref MapInitEvent args)
    {
        // Sync initial appearance state (e.g. a pack spawned already cut for testing).
        _appearance.SetData(ent.Owner, BloodPackVisuals.Cut, ent.Comp.Cut);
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

    private void OnInteractUsing(Entity<BloodPackComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled || ent.Comp.Cut)
            return;

        if (!_tool.HasQuality(args.Used, SharpToolQuality))
            return;

        args.Handled = true;
        RaiseLocalEvent(ent.Owner, new BloodPackHoledEvent(1));

        _popup.PopupEntity(
            Loc.GetString("blood-pack-poke-self", ("pack", ent.Owner), ("item", args.Used)),
            ent.Owner, args.User);
        _popup.PopupEntity(
            Loc.GetString("blood-pack-poke-others", ("user", args.User), ("pack", ent.Owner), ("item", args.Used)),
            ent.Owner, Filter.PvsExcept(args.User), true);

        _audio.PlayPvs(ent.Comp.PokeSound, ent.Owner);
    }

    private void OnAttacked(Entity<BloodPackComponent> ent, ref AttackedEvent args)
    {
        if (ent.Comp.Cut)
            return;

        if (!_tool.HasQuality(args.Used, SharpToolQuality))
            return;

        RipBloodPack(ent, args.User);
    }

    /// <summary>
    /// Transition the pack to the "cut" non-functional state, announce it, and play the rip sound.
    /// Server override also spills the remaining solution.
    /// </summary>
    protected virtual void RipBloodPack(Entity<BloodPackComponent> ent, EntityUid user)
    {
        if (ent.Comp.Cut)
            return;

        ent.Comp.Cut = true;
        ent.Comp.Holes = 0;
        Dirty(ent);
        _appearance.SetData(ent.Owner, BloodPackVisuals.Cut, true);

        _popup.PopupEntity(
            Loc.GetString("blood-pack-rip-self", ("pack", ent.Owner)),
            ent.Owner, user, PopupType.MediumCaution);
        _popup.PopupEntity(
            Loc.GetString("blood-pack-rip-others", ("user", user), ("pack", ent.Owner)),
            ent.Owner, Filter.PvsExcept(user), true, PopupType.MediumCaution);

        _audio.PlayPvs(ent.Comp.RipSound, ent.Owner);
    }
}

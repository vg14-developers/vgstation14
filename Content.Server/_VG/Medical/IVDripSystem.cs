using Content.Shared._VG.Medical;
using Content.Shared.Body;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DragDrop;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.Server._VG.Medical;

/// <summary>
/// Drives the IV drip machine:
///   - Accepts a reagent container via InteractUsing.
///   - Drag the drip onto a mob to attach; drag onto the already-attached patient to detach.
///   - On each ~2 s tick, injects reagents into the patient or draws blood out.
///   - Auto-detaches (with minor brute damage) if the patient walks more than MaxRange tiles.
///   - Empty-hand click ejects the container or detaches the patient.
///   - Alt-click toggles inject/draw mode (via AlternativeVerb).
///   - Examine shows mode, patient, and container contents.
/// </summary>
public sealed partial class IVDripSystem : EntitySystem
{
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private ContainerSystem _containers = default!;
    [Dependency] private IPrototypeManager _protoMan = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IVDripComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<IVDripComponent, DragDropDraggedEvent>(OnDragDropDragged);
        SubscribeLocalEvent<IVDripComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<IVDripComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<IVDripComponent, GetVerbsEvent<AlternativeVerb>>(OnGetAltVerbs);
        SubscribeLocalEvent<IVDripComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<IVDripComponent, EntInsertedIntoContainerMessage>(OnEntInserted);
        SubscribeLocalEvent<IVDripComponent, EntRemovedFromContainerMessage>(OnEntRemoved);

        SubscribeLocalEvent<InsideIVDripComponent, SolutionChangedEvent>(OnInsideSolutionChanged);
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Initialisation
    // ──────────────────────────────────────────────────────────────────────────

    private void OnInit(Entity<IVDripComponent> ent, ref ComponentInit args)
    {
        ent.Comp.ContainerSlot = _containers.EnsureContainer<ContainerSlot>(ent, IVDripComponent.ContainerSlotName);
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Update loop
    // ──────────────────────────────────────────────────────────────────────────

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<IVDripComponent>();
        while (query.MoveNext(out var uid, out var drip))
        {
            if (drip.AttachedPatient == null)
                continue;

            // Auto-detach if patient moved too far away.
            var patientUid = drip.AttachedPatient.Value;
            if (!IsInRange(uid, patientUid, drip.MaxRange))
            {
                YankDetach(uid, drip, patientUid);
                continue;
            }

            // Tick transfer.
            drip.TickAccumulator += frameTime;
            if (drip.TickAccumulator < drip.TickInterval)
                continue;

            drip.TickAccumulator -= drip.TickInterval;
            DoTick(uid, drip);
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Event handlers
    // ──────────────────────────────────────────────────────────────────────────

    private void OnDragDropDragged(Entity<IVDripComponent> ent, ref DragDropDraggedEvent args)
    {
        if (args.Handled)
            return;

        if (!HasComp<BodyComponent>(args.Target))
            return;

        // Drag drip onto the already-attached patient → detach.
        if (ent.Comp.AttachedPatient == args.Target)
        {
            DetachPatient(ent, ent.Comp, args.User);
            args.Handled = true;
            return;
        }

        // Drag drip onto a different mob while already attached → reject.
        if (ent.Comp.AttachedPatient != null)
        {
            _popup.PopupEntity(
                Loc.GetString("iv-drip-already-attached"),
                ent, args.User, PopupType.Small);
            return;
        }

        AttachPatient(ent, ent.Comp, args.Target, args.User);
        args.Handled = true;
    }

    private void OnInteractUsing(Entity<IVDripComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        var used = args.Used;

        // If a container is already inserted, do nothing (user must eject with empty hand first).
        if (ent.Comp.ContainerSlot.ContainedEntity != null)
        {
            _popup.PopupEntity(
                Loc.GetString("iv-drip-container-already-inserted"),
                ent, args.User, PopupType.Small);
            args.Handled = true;
            return;
        }

        // Accept beakers and similar dispenser-fitting containers, plus anything explicitly
        // marked as fitting in an IV drip (e.g. blood packs).
        var fitsAsDispenser = HasComp<FitsInDispenserComponent>(used)
            && _solutionContainer.TryGetFitsInDispenser(used, out _, out _);
        var fitsAsIVDrip = HasComp<FitsInIVDripComponent>(used);

        if (!fitsAsDispenser && !fitsAsIVDrip)
            return;

        InsertContainer(ent, ent.Comp, used, args.User);
        args.Handled = true;
    }

    private void OnInteractHand(Entity<IVDripComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled)
            return;

        // Empty-hand click: eject container if present, otherwise detach patient.
        if (ent.Comp.ContainerSlot.ContainedEntity != null)
        {
            EjectContainer(ent, ent.Comp, args.User);
            args.Handled = true;
            return;
        }

        if (ent.Comp.AttachedPatient != null)
        {
            DetachPatient(ent, ent.Comp, args.User);
            args.Handled = true;
            return;
        }
    }

    private void OnGetAltVerbs(Entity<IVDripComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanInteract || !args.CanAccess)
            return;

        var comp = ent.Comp;
        var user = args.User;

        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("iv-drip-verb-toggle-mode"),
            Act = () => ToggleMode(ent, comp, user),
        });
    }

    private void OnExamined(Entity<IVDripComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        var comp = ent.Comp;

        using (args.PushGroup(nameof(IVDripComponent)))
        {
            // Mode line.
            var modeKey = comp.DrawMode ? "iv-drip-examine-mode-draw" : "iv-drip-examine-mode-inject";
            args.PushMarkup(Loc.GetString(modeKey));

            // Patient line, with current blood level if attached.
            if (comp.AttachedPatient != null)
            {
                args.PushMarkup(Loc.GetString("iv-drip-examine-patient",
                    ("patient", Name(comp.AttachedPatient.Value))));

                if (TryComp<BloodstreamComponent>(comp.AttachedPatient.Value, out var bs))
                {
                    var percent = (int)Math.Round(_bloodstream.GetBloodLevel((comp.AttachedPatient.Value, bs)) * 100f);
                    args.PushMarkup(Loc.GetString("iv-drip-examine-patient-blood", ("percent", percent)));
                }
            }
            else
            {
                args.PushMarkup(Loc.GetString("iv-drip-examine-no-patient"));
            }

            // Container line — works for any solution-bearing container (beaker, blood pack, etc).
            var container = comp.ContainerSlot.ContainedEntity;
            if (container != null && TryGetContainerSolution(container.Value, out var sol))
            {
                args.PushMarkup(Loc.GetString("iv-drip-examine-container",
                    ("container", Name(container.Value)),
                    ("volume", sol.Volume),
                    ("maxVolume", sol.MaxVolume)));
            }
            else
            {
                args.PushMarkup(Loc.GetString("iv-drip-examine-no-container"));
            }
        }
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Container & fill visuals
    // ──────────────────────────────────────────────────────────────────────────

    private void OnEntInserted(Entity<IVDripComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != IVDripComponent.ContainerSlotName)
            return;

        EnsureComp<InsideIVDripComponent>(args.Entity);
        UpdateFillAppearance(ent);
    }

    private void OnEntRemoved(Entity<IVDripComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != IVDripComponent.ContainerSlotName)
            return;

        RemComp<InsideIVDripComponent>(args.Entity);
        UpdateFillAppearance(ent);
    }

    private void OnInsideSolutionChanged(Entity<InsideIVDripComponent> ent, ref SolutionChangedEvent args)
    {
        // While the marker is present, the container is parented to the drip via ContainerSlot.
        var parent = Transform(ent.Owner).ParentUid;
        if (TryComp<IVDripComponent>(parent, out var drip))
            UpdateFillAppearance((parent, drip));
    }

    /// <summary>
    /// Pushes the contained container's solution fill fraction and color to the drip's
    /// appearance so the SolutionContainerVisuals layer can render the reagent overlay.
    /// </summary>
    private void UpdateFillAppearance(Entity<IVDripComponent> ent)
    {
        if (!TryComp<AppearanceComponent>(ent, out var appearance))
            return;

        var container = ent.Comp.ContainerSlot.ContainedEntity;
        if (container == null || !TryGetContainerSolution(container.Value, out var sol) || sol.MaxVolume <= 0)
        {
            // No container or no resolvable solution → hide the fill layer.
            _appearance.SetData(ent, SolutionContainerVisuals.FillFraction, 0f, appearance);
            return;
        }

        _appearance.SetData(ent, SolutionContainerVisuals.FillFraction, sol.FillFraction, appearance);
        _appearance.SetData(ent, SolutionContainerVisuals.Color, sol.GetColor(_protoMan), appearance);
    }

    /// <summary>
    /// Resolves the primary solution on a container the drip can transfer with.
    /// Tries drawable, then injectable, then any solution on the entity.
    /// </summary>
    private bool TryGetContainerSolution(EntityUid container, out Solution sol)
    {
        if (_solutionContainer.TryGetDrawableSolution(container, out _, out var drawable))
        {
            sol = drawable;
            return true;
        }

        if (_solutionContainer.TryGetInjectableSolution(container, out _, out var injectable))
        {
            sol = injectable;
            return true;
        }

        foreach (var (_, solEnt) in _solutionContainer.EnumerateSolutions((container, null)))
        {
            sol = solEnt.Comp.Solution;
            return true;
        }

        sol = default!;
        return false;
    }

    // ──────────────────────────────────────────────────────────────────────────
    // Logic helpers
    // ──────────────────────────────────────────────────────────────────────────

    private void AttachPatient(Entity<IVDripComponent> ent, IVDripComponent comp, EntityUid patient, EntityUid user)
    {
        comp.AttachedPatient = patient;
        UpdateAppearance(ent, comp);

        _popup.PopupEntity(
            Loc.GetString("iv-drip-attached", ("patient", Name(patient))),
            ent, user, PopupType.Medium);
    }

    private void DetachPatient(Entity<IVDripComponent> ent, IVDripComponent comp, EntityUid? user = null)
    {
        if (comp.AttachedPatient == null)
            return;

        var patient = comp.AttachedPatient.Value;
        comp.AttachedPatient = null;
        UpdateAppearance(ent, comp);

        if (user != null)
        {
            _popup.PopupEntity(
                Loc.GetString("iv-drip-detached", ("patient", Name(patient))),
                ent, user.Value, PopupType.Small);
        }
    }

    /// <summary>
    /// Called when the patient yanks the IV by walking too far away.
    /// Deals minor brute damage and detaches.
    /// </summary>
    private void YankDetach(EntityUid uid, IVDripComponent comp, EntityUid patient)
    {
        // Minor blunt damage simulating the IV needle being yanked out.
        var damage = new DamageSpecifier();
        damage.DamageDict.Add("Blunt", FixedPoint2.New(comp.YankDamage));
        _damageable.TryChangeDamage(patient, damage, ignoreResistances: false);

        _popup.PopupEntity(
            Loc.GetString("iv-drip-yanked", ("patient", Name(patient))),
            uid, patient, PopupType.MediumCaution);

        comp.AttachedPatient = null;
        UpdateAppearance(uid, comp);
    }

    private void InsertContainer(Entity<IVDripComponent> ent, IVDripComponent comp, EntityUid container, EntityUid user)
    {
        _containers.Insert(container, comp.ContainerSlot);
        UpdateAppearance(ent, comp);

        _popup.PopupEntity(
            Loc.GetString("iv-drip-container-inserted", ("container", Name(container))),
            ent, user, PopupType.Small);
    }

    private void EjectContainer(Entity<IVDripComponent> ent, IVDripComponent comp, EntityUid user)
    {
        var container = comp.ContainerSlot.ContainedEntity;
        if (container == null)
            return;

        var ejected = container.Value;
        _containers.Remove(ejected, comp.ContainerSlot);
        UpdateAppearance(ent, comp);

        // Return to the user's hand or drop at their feet.
        if (!_hands.TryPickupAnyHand(user, ejected))
        {
            var coords = Transform(user).Coordinates;
            _transform.SetCoordinates(ejected, coords);
        }

        _popup.PopupEntity(
            Loc.GetString("iv-drip-container-ejected", ("container", Name(ejected))),
            ent, user, PopupType.Small);
    }

    private void ToggleMode(Entity<IVDripComponent> ent, IVDripComponent comp, EntityUid user)
    {
        comp.DrawMode = !comp.DrawMode;
        UpdateAppearance(ent, comp);

        var modeKey = comp.DrawMode ? "iv-drip-mode-switched-draw" : "iv-drip-mode-switched-inject";
        _popup.PopupEntity(Loc.GetString(modeKey), ent, user, PopupType.Small);
    }

    private void DoTick(EntityUid uid, IVDripComponent comp)
    {
        if (comp.AttachedPatient == null)
            return;

        var container = comp.ContainerSlot.ContainedEntity;
        if (container == null)
            return;

        var patient = comp.AttachedPatient.Value;

        if (!TryComp<BloodstreamComponent>(patient, out var bloodstream))
            return;

        if (comp.DrawMode)
        {
            // Draw blood out of patient into container — container must accept reagents (Injectable).
            if (!_solutionContainer.TryGetInjectableSolution(container.Value, out var containerSolnEnt, out _))
                return;

            if (!_solutionContainer.ResolveSolution(patient, bloodstream.BloodSolutionName, ref bloodstream.BloodSolution, out var bloodSol))
                return;

            if (bloodSol.Volume <= 0)
                return;

            var drawAmount = FixedPoint2.Min(comp.TransferAmount, bloodSol.Volume);
            var drawn = _solutionContainer.SplitSolution(bloodstream.BloodSolution.Value, drawAmount);

            if (drawn.Volume > 0)
            {
                if (!_solutionContainer.TryAddSolution(containerSolnEnt.Value, drawn))
                {
                    // Container is full — return drawn solution to patient and warn.
                    _bloodstream.TryAddToBloodstream((patient, bloodstream), drawn);
                    _popup.PopupEntity(
                        Loc.GetString("iv-drip-container-full"),
                        uid, patient, PopupType.SmallCaution);
                }
            }
        }
        else
        {
            // Inject from container into patient bloodstream — container must be drawable.
            if (!_solutionContainer.TryGetDrawableSolution(container.Value, out var containerSolnEnt, out var containerSolution))
                return;

            if (containerSolution.Volume <= 0)
                return;

            var transferAmount = FixedPoint2.Min(comp.TransferAmount, containerSolution.Volume);
            var toInject = _solutionContainer.SplitSolution(containerSolnEnt.Value, transferAmount);

            if (toInject.Volume > 0)
            {
                _bloodstream.TryAddToBloodstream((patient, bloodstream), toInject);
            }
        }
    }

    private bool IsInRange(EntityUid uid, EntityUid other, float range)
    {
        return _transform.InRange(uid, other, range);
    }

    private void UpdateAppearance(EntityUid uid, IVDripComponent comp)
    {
        if (!TryComp<AppearanceComponent>(uid, out var appearance))
            return;

        var hooked = comp.AttachedPatient != null;
        var state = (hooked, comp.DrawMode) switch
        {
            (false, false) => IVDripVisualState.UnhookedInject,
            (false, true)  => IVDripVisualState.UnhookedDraw,
            (true,  false) => IVDripVisualState.HookedInject,
            (true,  true)  => IVDripVisualState.HookedDraw,
        };
        _appearance.SetData(uid, IVDripVisuals.State, state, appearance);
    }
}

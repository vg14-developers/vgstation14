using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.DragDrop;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Popups;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Serialization;

namespace Content.Server._VG.Medical;

/// <summary>
/// Drives the VG IV drip machine:
///   - Accepts a reagent container via InteractUsing.
///   - Attaches to a patient via DragDropTarget.
///   - On each ~2 s tick, injects reagents into the patient or draws blood out.
///   - Auto-detaches (with minor brute damage) if the patient walks more than MaxRange tiles.
///   - Mode toggled by an empty-hand activation (ActivateInWorldEvent / alt-click).
///   - Examine shows mode, patient, and container contents.
/// </summary>
public sealed class IVDripSystem : EntitySystem
{
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private TransformSystem _transform = default!;
    [Dependency] private ContainerSystem _containers = default!;

    /// <summary>
    /// Net-serialisable visual keys for GenericVisualizer in the YAML prototype.
    /// </summary>
    [Serializable, NetSerializable]
    public enum IVDripVisuals : byte
    {
        /// <summary>True when a patient is attached.</summary>
        Hooked,
        /// <summary>True when in draw mode.</summary>
        DrawMode,
    }

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<IVDripComponent, ComponentInit>(OnInit);
        SubscribeLocalEvent<IVDripComponent, DragDropTargetEvent>(OnDragDropTarget);
        SubscribeLocalEvent<IVDripComponent, CanDropTargetEvent>(OnCanDrop);
        SubscribeLocalEvent<IVDripComponent, InteractUsingEvent>(OnInteractUsing);
        SubscribeLocalEvent<IVDripComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<IVDripComponent, ActivateInWorldEvent>(OnActivateInWorld);
        SubscribeLocalEvent<IVDripComponent, ExaminedEvent>(OnExamined);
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

    private void OnCanDrop(Entity<IVDripComponent> ent, ref CanDropTargetEvent args)
    {
        if (args.Handled)
            return;
        // Accept any entity that has a BodyComponent (i.e. is a living mob).
        args.CanDrop = HasComp<BodyComponent>(args.Dragged);
        args.Handled = true;
    }

    private void OnDragDropTarget(Entity<IVDripComponent> ent, ref DragDropTargetEvent args)
    {
        if (args.Handled)
            return;

        if (!HasComp<BodyComponent>(args.Dragged))
            return;

        if (ent.Comp.AttachedPatient != null)
        {
            _popup.PopupEntity(
                Loc.GetString("iv-drip-already-attached"),
                ent, args.User, PopupType.Small);
            return;
        }

        AttachPatient(ent, ent.Comp, args.Dragged, args.User);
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

        // Check if the used entity is a FitsInDispenser solution container (beaker, blood pack, etc.).
        if (!TryComp<FitsInDispenserComponent>(used, out _) ||
            !_solutionContainer.TryGetFitsInDispenser(used, out _, out _))
        {
            return;
        }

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

    private void OnActivateInWorld(Entity<IVDripComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled)
            return;

        // Alt-click / activate toggles inject/draw mode.
        ToggleMode(ent, ent.Comp, args.User);
        args.Handled = true;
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

            // Patient line.
            if (comp.AttachedPatient != null)
            {
                args.PushMarkup(Loc.GetString("iv-drip-examine-patient",
                    ("patient", Name(comp.AttachedPatient.Value))));
            }
            else
            {
                args.PushMarkup(Loc.GetString("iv-drip-examine-no-patient"));
            }

            // Container line.
            var container = comp.ContainerSlot.ContainedEntity;
            if (container != null)
            {
                if (_solutionContainer.TryGetFitsInDispenser(container.Value, out _, out var sol))
                {
                    args.PushMarkup(Loc.GetString("iv-drip-examine-container",
                        ("container", Name(container.Value)),
                        ("volume", sol.Volume),
                        ("maxVolume", sol.MaxVolume)));
                }
            }
            else
            {
                args.PushMarkup(Loc.GetString("iv-drip-examine-no-container"));
            }
        }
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

        if (!_solutionContainer.TryGetFitsInDispenser(container.Value, out var containerSolnEnt, out var containerSolution))
            return;

        if (comp.DrawMode)
        {
            // Draw blood out of patient into container.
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
            // Inject from container into patient bloodstream.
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

        _appearance.SetData(uid, IVDripVisuals.Hooked, comp.AttachedPatient != null, appearance);
        _appearance.SetData(uid, IVDripVisuals.DrawMode, comp.DrawMode, appearance);
    }
}

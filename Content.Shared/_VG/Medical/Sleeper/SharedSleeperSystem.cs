using Content.Shared.Administration.Logs;
using Content.Shared.Body;
using Content.Shared.Climbing.Systems;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.DragDrop;
using Content.Shared.Emag.Systems;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Components;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Standing;
using Content.Shared.UserInterface;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Serialization;
using Robust.Shared.Timing;

namespace Content.Shared._VG.Medical.Sleeper;

public abstract partial class SharedSleeperSystem : EntitySystem
{
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] protected IGameTiming Timing = default!;
    [Dependency] private ClimbSystem _climb = default!;
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] protected SharedAppearanceSystem Appearance = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StandingStateSystem _standingState = default!;
    [Dependency] protected SharedUserInterfaceSystem UI = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SleeperComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<SleeperComponent, CanDropTargetEvent>(OnCanDropOn);
        SubscribeLocalEvent<SleeperComponent, DragDropTargetEvent>(OnDragDropOn);
        SubscribeLocalEvent<SleeperComponent, SleeperDragFinished>(OnDragFinished);
        SubscribeLocalEvent<SleeperComponent, InteractHandEvent>(OnInteractHand);
        SubscribeLocalEvent<SleeperComponent, GetVerbsEvent<AlternativeVerb>>(AddEjectVerb);
        SubscribeLocalEvent<SleeperComponent, GotEmaggedEvent>(OnEmagged);
        SubscribeLocalEvent<SleeperComponent, ActivatableUIOpenAttemptEvent>(OnActivateUIAttempt);
        SubscribeLocalEvent<SleeperComponent, EntRemovedFromContainerMessage>(OnEjectedFromContainer);
        SubscribeLocalEvent<SleeperComponent, EntInsertedIntoContainerMessage>(OnInsertedIntoContainer);
        SubscribeLocalEvent<SleeperComponent, PowerChangedEvent>(OnPowerChanged);
    }

    private void OnComponentInit(Entity<SleeperComponent> ent, ref ComponentInit args)
    {
        ent.Comp.BodyContainer = _container.EnsureContainer<ContainerSlot>(ent.Owner, SleeperComponent.BodyContainerName);
    }

    private void OnCanDropOn(Entity<SleeperComponent> ent, ref CanDropTargetEvent args)
    {
        if (args.Handled)
            return;

        args.CanDrop = HasComp<BodyComponent>(args.Dragged) || HasComp<MobStateComponent>(args.Dragged);
        args.Handled = true;
    }

    private void OnDragDropOn(Entity<SleeperComponent> ent, ref DragDropTargetEvent args)
    {
        if (ent.Comp.BodyContainer.ContainedEntity != null)
            return;

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.EntryDelay,
            new SleeperDragFinished(), ent, target: args.Dragged, used: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = false,
        };
        _doAfter.TryStartDoAfter(doAfter);
        args.Handled = true;
    }

    private void OnDragFinished(Entity<SleeperComponent> ent, ref SleeperDragFinished args)
    {
        if (args.Cancelled || args.Handled || args.Args.Target == null)
            return;

        if (InsertOccupant(ent, args.Args.Target.Value))
        {
            _adminLogger.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(args.User)} inserted {ToPrettyString(args.Args.Target.Value)} into {ToPrettyString(ent.Owner)}");
        }

        args.Handled = true;
    }

    /// <summary>
    /// Click-with-empty-hand on the sleeper while standing on/next to it triggers
    /// a self-insert. Players normally pre-position themselves and then click.
    /// </summary>
    private void OnInteractHand(Entity<SleeperComponent> ent, ref InteractHandEvent args)
    {
        if (args.Handled || ent.Comp.BodyContainer.ContainedEntity != null)
            return;

        if (!HasComp<MobStateComponent>(args.User))
            return;

        var doAfter = new DoAfterArgs(EntityManager, args.User, ent.Comp.EntryDelay,
            new SleeperDragFinished(), ent, target: args.User, used: ent)
        {
            BreakOnDamage = true,
            BreakOnMove = true,
            NeedHand = false,
        };
        if (_doAfter.TryStartDoAfter(doAfter))
            args.Handled = true;
    }

    private void AddEjectVerb(Entity<SleeperComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        if (ent.Comp.BodyContainer.ContainedEntity == null)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("sleeper-verb-noun-occupant"),
            Category = VerbCategory.Eject,
            Priority = 1,
            Act = () => TryEjectOccupant(ent, user),
        });
    }

    private void OnActivateUIAttempt(Entity<SleeperComponent> ent, ref ActivatableUIOpenAttemptEvent args)
    {
        if (args.Cancelled)
            return;

        // The occupant themself shouldn't be able to operate their own sleeper.
        if (ent.Comp.BodyContainer.ContainedEntity == args.User)
            args.Cancel();
    }

    private void OnEjectedFromContainer(Entity<SleeperComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID != SleeperComponent.BodyContainerName)
            return;

        UpdateAppearance(ent);
        OnOccupantChanged(ent);
    }

    private void OnInsertedIntoContainer(Entity<SleeperComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID != SleeperComponent.BodyContainerName)
            return;

        // Close the UI on the entity being inserted (so they can't operate it).
        UI.CloseUi(ent.Owner, SleeperUiKey.Key, args.Entity);
        UpdateAppearance(ent);
        OnOccupantChanged(ent);
    }

    private void OnPowerChanged(Entity<SleeperComponent> ent, ref PowerChangedEvent args)
    {
        if (Terminating(ent))
            return;

        if (!args.Powered)
        {
            var occupant = ent.Comp.BodyContainer.ContainedEntity;
            // Surface a "power lost" cue *before* the UI closes — the server
            // system overrides OnPowerLost to popup the actor.
            OnPowerLost(ent, occupant);
            UI.CloseUi(ent.Owner, SleeperUiKey.Key);
            // Spec: "machine breaks on power-loss (BUI closes, eject occurs)."
            EjectOccupant(ent);
        }

        UpdateAppearance(ent);
    }

    /// <summary>
    /// Hook fired on the SERVER when the sleeper loses power and is about to
    /// eject its occupant. Default is a no-op; the server overrides to popup.
    /// </summary>
    protected virtual void OnPowerLost(Entity<SleeperComponent> ent, EntityUid? occupant)
    {
    }

    /// <summary>
    /// Server hook for emag side effects. Antagonist content.
    /// </summary>
    protected virtual void OnEmagged(Entity<SleeperComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_emag.CompareFlag(args.Type, EmagType.Interaction))
            return;

        if (ent.Comp.Emagged)
            return;

        ent.Comp.Emagged = true;
        Dirty(ent);
        args.Handled = true;
    }

    public bool InsertOccupant(Entity<SleeperComponent> ent, EntityUid target)
    {
        if (ent.Comp.BodyContainer.ContainedEntity != null)
            return false;

        if (!HasComp<MobStateComponent>(target))
            return false;

        var xform = Transform(target);
        if (!_container.Insert((target, xform), ent.Comp.BodyContainer))
            return false;

        // Force-stand so the sprite overlays cleanly, matching the cryopod pattern.
        _standingState.Stand(target, force: true);
        return true;
    }

    public void TryEjectOccupant(Entity<SleeperComponent> ent, EntityUid user)
    {
        var ejected = EjectOccupant(ent);
        if (ejected != null)
        {
            _adminLogger.Add(LogType.Action, LogImpact.Medium,
                $"{ToPrettyString(ejected.Value)} ejected from {ToPrettyString(ent.Owner)} by {ToPrettyString(user)}");
        }
    }

    public EntityUid? EjectOccupant(Entity<SleeperComponent> ent)
    {
        if (ent.Comp.BodyContainer.ContainedEntity is not { Valid: true } contained)
            return null;

        _container.Remove(contained, ent.Comp.BodyContainer);

        // Restore the correct stance for the patient.
        if (_mobState.IsIncapacitated(contained))
            _standingState.Down(contained);
        else
            _standingState.Stand(contained);

        _climb.ForciblySetClimbing(contained, ent.Owner);
        return contained;
    }

    protected virtual void UpdateAppearance(Entity<SleeperComponent> ent)
    {
        if (!TryComp<AppearanceComponent>(ent.Owner, out var appearance))
            return;

        var hasOccupant = ent.Comp.BodyContainer?.ContainedEntity != null;
        Appearance.SetData(ent.Owner, SleeperVisuals.ContainsEntity, hasOccupant, appearance);
    }

    /// <summary>
    /// Hook for the server system — called whenever the occupant slot changes so
    /// the open UI can refresh and per-occupant state (e.g. emag damage timers)
    /// can reset.
    /// </summary>
    protected virtual void OnOccupantChanged(Entity<SleeperComponent> ent)
    {
    }

    [Serializable, NetSerializable]
    public sealed partial class SleeperDragFinished : SimpleDoAfterEvent;
}

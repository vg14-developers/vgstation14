using Content.Server.Forensics;
using Content.Shared._vg.Laundry;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Content.Shared.Verbs;
using Robust.Server.Containers;
using Robust.Server.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._vg.Laundry;

/// <summary>
/// Drives the washing machine's core wash loop. Faithful port of vg13
/// <c>/obj/machinery/washing_machine</c> (<c>code/game/machinery/washing_machine.dm:1</c>):
/// the player loads valid clothing (vg13 whitelist <c>:65</c>; here the standard
/// <c>Storage</c> component with a tag whitelist), starts a cycle
/// (<c>start()</c> verb <c>:91</c>), the cycle runs for a timed duration
/// (<c>sleep(20 SECONDS * speed_coefficient)</c> <c>:99</c>), and on completion every
/// loaded item is cleaned of blood (<c>clean_blood()</c> <c>:106</c>).
///
/// vg13's <c>clean_blood()</c> (<c>code/game/atoms.dm:823</c>) wipes
/// <c>blood_DNA</c> + germ level; the SS14 analogue of bloody clothing is the
/// blood DNA recorded on its <see cref="ForensicsComponent"/>, so the cycle clears
/// that (respecting <c>CanDnaBeCleaned</c>). It deliberately does NOT touch
/// fingerprints/fibers — vg13's <c>clean_blood()</c> leaves those alone.
/// </summary>
public sealed class WashingMachineSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly ContainerSystem _container = default!;
    [Dependency] private readonly SharedAppearanceSystem _appearance = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WashingMachineComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<WashingMachineComponent, GetVerbsEvent<ActivationVerb>>(OnGetVerbs);
        SubscribeLocalEvent<WashingMachineComponent, EntInsertedIntoContainerMessage>(OnContentsChanged);
        SubscribeLocalEvent<WashingMachineComponent, EntRemovedFromContainerMessage>(OnContentsChanged);
        SubscribeLocalEvent<WashingMachineComponent, StorageInteractAttemptEvent>(OnStorageInteractAttempt);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<WashingMachineComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.CycleEndsAt is not { } endsAt)
                continue;

            if (_timing.CurTime >= endsAt)
                FinishCycle((uid, comp));
        }
    }

    private void OnMapInit(Entity<WashingMachineComponent> ent, ref MapInitEvent args)
    {
        UpdateAppearance(ent);
    }

    private void OnGetVerbs(Entity<WashingMachineComponent> ent, ref GetVerbsEvent<ActivationVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract)
            return;

        // vg13 only lets start() run from the loaded-and-shut state (wash_state == 4),
        // and refuses while busy (washing_machine.dm:95).
        if (ent.Comp.CycleEndsAt != null || !HasLaundry(ent))
            return;

        var user = args.User;
        args.Verbs.Add(new ActivationVerb
        {
            Text = Loc.GetString("washing-machine-verb-start"),
            Icon = new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/bubbles.svg.192dpi.png")),
            Act = () => TryStartCycle(ent, user),
        });
    }

    /// <summary>
    /// Begins a wash cycle if one is not already running and the drum has laundry
    /// in it. Mirrors vg13 <c>start()</c> (<c>washing_machine.dm:91</c>).
    /// </summary>
    public bool TryStartCycle(Entity<WashingMachineComponent> ent, EntityUid? user = null)
    {
        if (ent.Comp.CycleEndsAt != null)
            return false;

        if (!HasLaundry(ent))
        {
            if (user is { } u)
                _popup.PopupEntity(Loc.GetString("washing-machine-popup-empty"), ent.Owner, u);
            return false;
        }

        ent.Comp.CycleEndsAt = _timing.CurTime + ent.Comp.WashDuration;
        Dirty(ent);

        UpdateAppearance(ent);

        if (user is { } actor)
            _popup.PopupEntity(Loc.GetString("washing-machine-popup-start"), ent.Owner, actor);

        return true;
    }

    /// <summary>
    /// Cycle elapsed: clean blood off every loaded item, then return to idle.
    /// Mirrors vg13's post-sleep loop (<c>washing_machine.dm:104-107</c>).
    /// </summary>
    private void FinishCycle(Entity<WashingMachineComponent> ent)
    {
        ent.Comp.CycleEndsAt = null;
        Dirty(ent);

        if (_container.TryGetContainer(ent.Owner, ent.Comp.Container, out var container))
        {
            foreach (var item in container.ContainedEntities)
                CleanBlood(item);
        }

        UpdateAppearance(ent);
    }

    /// <summary>
    /// SS14 analogue of vg13 <c>/atom/clean_blood()</c> (<c>code/game/atoms.dm:823</c>):
    /// removes the blood DNA recorded on the item, leaving prints/fibers intact.
    /// </summary>
    private void CleanBlood(EntityUid item)
    {
        if (!TryComp<ForensicsComponent>(item, out var forensics))
            return;

        if (forensics.CanDnaBeCleaned && forensics.DNAs.Count > 0)
            forensics.DNAs = new();
    }

    private void OnContentsChanged(Entity<WashingMachineComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.Container)
            UpdateAppearance(ent);
    }

    private void OnContentsChanged(Entity<WashingMachineComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        if (args.Container.ID == ent.Comp.Container)
            UpdateAppearance(ent);
    }

    /// <summary>
    /// Lock the drum shut while a cycle is running, mirroring vg13's busy state
    /// where the door cannot be opened (<c>washing_machine.dm:96</c>).
    /// </summary>
    private void OnStorageInteractAttempt(Entity<WashingMachineComponent> ent, ref StorageInteractAttemptEvent args)
    {
        if (ent.Comp.CycleEndsAt != null)
            args.Cancelled = true;
    }

    private bool HasLaundry(Entity<WashingMachineComponent> ent)
    {
        return _container.TryGetContainer(ent.Owner, ent.Comp.Container, out var container)
            && container.ContainedEntities.Count > 0;
    }

    private void UpdateAppearance(Entity<WashingMachineComponent> ent)
    {
        var state = ent.Comp.CycleEndsAt != null
            ? WashingMachineVisualState.Running
            : HasLaundry(ent)
                ? WashingMachineVisualState.ClosedLoaded
                : WashingMachineVisualState.ClosedEmpty;

        _appearance.SetData(ent.Owner, WashingMachineVisuals.State, state);
    }
}

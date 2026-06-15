using System.Linq;
using Content.Server.Power.Components;
using Content.Shared._vg.Paperwork;
using Content.Shared.Administration.Logs;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.NameModifier.Components;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.Power.EntitySystems;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;
using static Content.Shared._vg.Paperwork.PhotocopierComponent;

namespace Content.Server._vg.Paperwork;

/// <summary>
/// Server logic for the photocopier. Port of vg13
/// /obj/machinery/photocopier (code/modules/paperwork/photocopier.dm,
/// vg13_sha 8f05182163946c4133aa829e5e4ea96c1abc3d37). Only the paper-copy path
/// (photocopier.dm:46-77) is ported; see the PR body for surfaced scope candidates.
/// </summary>
public sealed partial class PhotocopierSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;
    [Dependency] private PaperSystem _paper = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedPowerStateSystem _powerState = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private IGameTiming _timing = default!;

    private const string PaperSlotId = "paperSlot";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PhotocopierComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<PhotocopierComponent, ComponentRemove>(OnComponentRemove);

        SubscribeLocalEvent<PhotocopierComponent, EntInsertedIntoContainerMessage>(OnItemSlotChanged);
        SubscribeLocalEvent<PhotocopierComponent, EntRemovedFromContainerMessage>(OnItemSlotChanged);
        SubscribeLocalEvent<PhotocopierComponent, PowerChangedEvent>(OnPowerChanged);
        SubscribeLocalEvent<PhotocopierComponent, InteractUsingEvent>(OnInteractUsing);

        SubscribeLocalEvent<PhotocopierComponent, AfterActivatableUIOpenEvent>(OnUiOpened);
        SubscribeLocalEvent<PhotocopierComponent, PhotocopierCopyMessage>(OnCopyPressed);
        SubscribeLocalEvent<PhotocopierComponent, PhotocopierStopMessage>(OnStopPressed);
        SubscribeLocalEvent<PhotocopierComponent, PhotocopierAddCopyMessage>(OnAddPressed);
        SubscribeLocalEvent<PhotocopierComponent, PhotocopierRemoveCopyMessage>(OnRemovePressed);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<PhotocopierComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (!comp.Copying)
                continue;

            if (_timing.CurTime < comp.NextCopyTime)
                continue;

            ProcessCopy(uid, comp);
        }
    }

    private void OnComponentInit(EntityUid uid, PhotocopierComponent comp, ComponentInit args)
    {
        _itemSlots.AddItemSlot(uid, PaperSlotId, comp.PaperSlot);
    }

    private void OnComponentRemove(EntityUid uid, PhotocopierComponent comp, ComponentRemove args)
    {
        _itemSlots.RemoveItemSlot(uid, comp.PaperSlot);
    }

    private void OnItemSlotChanged(EntityUid uid, PhotocopierComponent comp, ContainerModifiedMessage args)
    {
        if (!comp.Initialized)
            return;

        if (args.Container.ID != comp.PaperSlot.ID)
            return;

        // Inserting or removing paper cancels any running job (vg13 attackby:301-307
        // cancels the print job whenever the copier is interacted with).
        StopCopying(uid, comp);
        UpdateUserInterface(uid, comp);
    }

    private void OnPowerChanged(EntityUid uid, PhotocopierComponent comp, ref PowerChangedEvent args)
    {
        // Losing power halts the print job (vg13 machines stop processing when unpowered).
        if (!args.Powered && comp.Copying)
            StopCopying(uid, comp);

        UpdateUserInterface(uid, comp);
    }

    private void OnUiOpened(EntityUid uid, PhotocopierComponent comp, AfterActivatableUIOpenEvent args)
    {
        UpdateUserInterface(uid, comp);
    }

    private void OnCopyPressed(EntityUid uid, PhotocopierComponent comp, PhotocopierCopyMessage args)
    {
        StartCopying(uid, comp, args.Actor);
    }

    private void OnStopPressed(EntityUid uid, PhotocopierComponent comp, PhotocopierStopMessage args)
    {
        StopCopying(uid, comp);
        UpdateUserInterface(uid, comp);
    }

    private void OnAddPressed(EntityUid uid, PhotocopierComponent comp, PhotocopierAddCopyMessage args)
    {
        // vg13 caps the count at maxcopies (photocopier.dm:165-167).
        if (comp.Copies < comp.MaxCopies)
        {
            comp.Copies++;
            Dirty(uid, comp);
            UpdateUserInterface(uid, comp);
        }
    }

    private void OnRemovePressed(EntityUid uid, PhotocopierComponent comp, PhotocopierRemoveCopyMessage args)
    {
        // vg13 keeps the count at a minimum of 1 (photocopier.dm:152-154).
        if (comp.Copies > 1)
        {
            comp.Copies--;
            Dirty(uid, comp);
            UpdateUserInterface(uid, comp);
        }
    }

    private void OnInteractUsing(EntityUid uid, PhotocopierComponent comp, InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        // Replacing toner: only accepted when the machine is fully out of toner, and it
        // refills to MaxToner and consumes the cartridge (vg13 photocopier.dm:332-341).
        if (!HasComp<TonerCartridgeComponent>(args.Used))
            return;

        args.Handled = true;

        if (comp.Toner > 0)
        {
            _popup.PopupEntity(Loc.GetString("photocopier-toner-not-empty"), uid, args.User);
            return;
        }

        comp.Toner = comp.MaxToner;
        Dirty(uid, comp);
        QueueDel(args.Used);
        _popup.PopupEntity(Loc.GetString("photocopier-toner-inserted", ("machine", uid)), uid, args.User);
        UpdateUserInterface(uid, comp);
    }

    private void StartCopying(EntityUid uid, PhotocopierComponent comp, EntityUid user)
    {
        if (comp.Copying)
        {
            _popup.PopupEntity(Loc.GetString("photocopier-busy"), uid, user);
            return;
        }

        if (!IsPowered(uid))
            return;

        if (comp.PaperSlot.Item is not { } paper || !HasComp<PaperComponent>(paper))
            return;

        if (comp.Toner <= 0)
        {
            _popup.PopupEntity(Loc.GetString("photocopier-no-toner"), uid, user);
            return;
        }

        // vg13 clamps copies to 0..10 before the job (photocopier.dm:49).
        comp.RemainingCopies = Math.Clamp(comp.Copies, 0, comp.MaxCopies);
        if (comp.RemainingCopies <= 0)
            return;

        comp.Copying = true;
        comp.NextCopyTime = _timing.CurTime;
        _powerState.TrySetWorkingState(uid, true);
        SetCopyingVisuals(uid, true);
        Dirty(uid, comp);

        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(user):actor} started a {comp.RemainingCopies}-copy job on {ToPrettyString(uid):tool} of {ToPrettyString(paper):subject}");

        UpdateUserInterface(uid, comp);
    }

    private void ProcessCopy(EntityUid uid, PhotocopierComponent comp)
    {
        if (comp.RemainingCopies <= 0 || comp.Toner <= 0 || !IsPowered(uid)
            || comp.PaperSlot.Item is not { } source || !TryComp<PaperComponent>(source, out var sourcePaper))
        {
            StopCopying(uid, comp);
            UpdateUserInterface(uid, comp);
            return;
        }

        // Duplicate the source paper: same prototype, content, name and stamps
        // (vg13 photocopier.dm:53-67 copies type, info, name, fields).
        var protoId = MetaData(source).EntityPrototype?.ID ?? comp.FallbackPaperProto.Id;
        var printed = Spawn(protoId, Transform(uid).Coordinates);

        if (TryComp<PaperComponent>(printed, out var printedPaper))
        {
            _paper.SetContent((printed, printedPaper), sourcePaper.Content);

            if (sourcePaper.StampState != null)
            {
                foreach (var stamp in sourcePaper.StampedBy)
                {
                    _paper.TryStamp((printed, printedPaper), stamp, sourcePaper.StampState);
                }
            }
        }

        var sourceName = CompOrNull<NameModifierComponent>(source)?.BaseName ?? MetaData(source).EntityName;
        _metaData.SetEntityName(printed, sourceName);

        comp.Toner--;
        comp.RemainingCopies--;
        _audio.PlayPvs(comp.PrintSound, uid);

        if (comp.RemainingCopies <= 0 || comp.Toner <= 0)
            StopCopying(uid, comp);
        else
            comp.NextCopyTime = _timing.CurTime + comp.CopyDelay;

        Dirty(uid, comp);
        UpdateUserInterface(uid, comp);
    }

    private void StopCopying(EntityUid uid, PhotocopierComponent comp)
    {
        if (!comp.Copying)
            return;

        comp.Copying = false;
        comp.RemainingCopies = 0;
        _powerState.TrySetWorkingState(uid, false);
        SetCopyingVisuals(uid, false);
        Dirty(uid, comp);
    }

    private void SetCopyingVisuals(EntityUid uid, bool copying)
    {
        if (TryComp<AppearanceComponent>(uid, out var appearance))
            _appearance.SetData(uid, PhotocopierVisuals.Copying, copying, appearance);
    }

    private bool IsPowered(EntityUid uid)
    {
        return !TryComp<ApcPowerReceiverComponent>(uid, out var receiver) || receiver.Powered;
    }

    private void UpdateUserInterface(EntityUid uid, PhotocopierComponent comp)
    {
        var paperInserted = comp.PaperSlot.HasItem;
        _ui.SetUiState(uid, PhotocopierUiKey.Key,
            new PhotocopierUiState(comp.Toner, comp.Copies, comp.MaxCopies, paperInserted, comp.Copying));
    }
}

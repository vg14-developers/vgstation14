using Content.Server.Chat.Systems;
using Content.Server.Forensics;
using Content.Shared._vg.Storage;
using Content.Shared.Administration.Logs;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.Lock;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Storage.Components;
using Content.Shared.Storage.EntitySystems;
using Content.Shared.Verbs;
using Robust.Shared.Containers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._vg.Storage;

/// <summary>
/// Runs the suit storage unit's UV decontamination cycle. Faithful port of vg13
/// <c>/obj/machinery/suit_storage_unit/proc/start_UV</c>
/// (<c>code/game/machinery/suit_storage_unit.dm:480</c>).
///
/// The cycle is offered as a verb while the unit is closed and holds something.
/// At the low (185nm) intensity it wipes forensics off everything inside — the
/// SS14 analog of vg13's per-item <c>clean_blood()</c>/<c>decontaminate()</c>
/// (<c>:514-536</c>). Cranked to super (15nm) it instead incinerates the contents
/// (<c>:537</c>). Either way a biological occupant trapped inside is burned every
/// 5 s tick (<c>:498-510</c>).
/// </summary>
public sealed partial class SuitStorageDecontaminationSystem : EntitySystem
{
    private static readonly ProtoId<EmotePrototype> ScreamEmote = "Scream";

    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private LockSystem _lock = default!;
    [Dependency] private SharedEntityStorageSystem _entityStorage = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SuitStorageDecontaminationComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SuitStorageDecontaminationComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (comp.CycleEndsAt is not { } endsAt)
                continue;

            // Burn ticks land at the same cadence vg13 sleeps the cycle (every 5 s),
            // up to the configured tick count. suit_storage_unit.dm:498-510.
            if (comp.BurnTicksDone < comp.OccupantBurnTicks && _timing.CurTime >= comp.NextBurnAt)
            {
                BurnOccupant((uid, comp));
                comp.BurnTicksDone++;
                comp.NextBurnAt = comp.NextBurnAt + comp.CycleDuration / comp.OccupantBurnTicks;
            }

            if (_timing.CurTime >= endsAt)
                FinishCycle((uid, comp));
        }
    }

    private void OnGetVerbs(Entity<SuitStorageDecontaminationComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        // Hide the verb mid-cycle so it can't be re-armed.
        if (ent.Comp.CycleEndsAt != null)
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Text = Loc.GetString("suit-storage-decontamination-verb"),
            Act = () => TryStartCycle(ent, user),
        });
    }

    /// <summary>
    /// Validates the cycle gates and arms it. Mirrors the early-return checks at the
    /// top of vg13 <c>start_UV</c> (<c>suit_storage_unit.dm:481-489</c>).
    /// </summary>
    public bool TryStartCycle(Entity<SuitStorageDecontaminationComponent> ent, EntityUid? user = null)
    {
        // Already running. suit_storage_unit.dm:481 (isUV)
        if (ent.Comp.CycleEndsAt != null)
            return false;

        if (!TryComp<EntityStorageComponent>(ent, out var storage))
            return false;

        // Must be closed. suit_storage_unit.dm:481 (isopen)
        if (storage.Open)
        {
            PopupUser("suit-storage-decontamination-open", ent.Owner, user);
            return false;
        }

        var contents = storage.Contents.ContainedEntities;

        // Empty bays — nothing to disinfect. suit_storage_unit.dm:486
        if (contents.Count == 0)
        {
            PopupUser("suit-storage-decontamination-empty", ent.Owner, user);
            return false;
        }

        // A living occupant blocks the cycle while safeties are on. suit_storage_unit.dm:483
        var occupant = GetOccupant(storage);
        if (occupant != null && !ent.Comp.SuperUv)
        {
            PopupUser("suit-storage-decontamination-occupant", ent.Owner, user);
            return false;
        }

        // Lock an occupant in for the duration. suit_storage_unit.dm:492-493
        if (occupant != null)
            _lock.Lock(ent.Owner, null);

        var now = _timing.CurTime;
        ent.Comp.CycleEndsAt = now + ent.Comp.CycleDuration;
        ent.Comp.BurnTicksDone = 0;
        ent.Comp.NextBurnAt = now + ent.Comp.CycleDuration / ent.Comp.OccupantBurnTicks;
        Dirty(ent);

        if (occupant != null)
        {
            _adminLogger.Add(LogType.Damaged, ent.Comp.SuperUv ? LogImpact.High : LogImpact.Medium,
                $"{ToPrettyString(user)} started a suit storage {(ent.Comp.SuperUv ? "super-UV" : "UV")} cycle on {ToPrettyString(ent.Owner)} with {ToPrettyString(occupant.Value)} trapped inside");
        }

        PopupUser("suit-storage-decontamination-start", ent.Owner, user);
        return true;
    }

    /// <summary>Applies one burn tick to a trapped occupant. suit_storage_unit.dm:500-510.</summary>
    private void BurnOccupant(Entity<SuitStorageDecontaminationComponent> ent)
    {
        if (!TryComp<EntityStorageComponent>(ent, out var storage))
            return;

        var occupant = GetOccupant(storage);
        if (occupant is not { } mob)
            return;

        var amount = ent.Comp.SuperUv
            ? _random.Next(ent.Comp.SuperOccupantBurnMin, ent.Comp.SuperOccupantBurnMax + 1)
            : _random.Next(ent.Comp.OccupantBurnMin, ent.Comp.OccupantBurnMax + 1);

        if (ent.Comp.BurnDamage.DamageDict.Count > 0)
            _damageable.TryChangeDamage(mob, ent.Comp.BurnDamage * amount, ignoreResistances: true, origin: ent.Owner);

        // vg13 occupant.audible_scream(). suit_storage_unit.dm:506/510
        _chat.TryEmoteWithChat(mob, ScreamEmote);
    }

    /// <summary>
    /// Cycle elapsed: at low intensity wipe forensics off the contents; at super
    /// intensity destroy them, break open and dump. suit_storage_unit.dm:511-545.
    /// </summary>
    private void FinishCycle(Entity<SuitStorageDecontaminationComponent> ent)
    {
        ent.Comp.CycleEndsAt = null;
        ent.Comp.BurnTicksDone = 0;
        Dirty(ent);

        if (!TryComp<EntityStorageComponent>(ent, out var storage))
            return;

        var contents = new List<EntityUid>(storage.Contents.ContainedEntities);

        if (ent.Comp.SuperUv)
        {
            // Super-cycle: incinerate everything, then grind open. suit_storage_unit.dm:537-545.
            foreach (var item in contents)
            {
                // Never delete a living occupant; they get ejected when the unit grinds open.
                if (HasComp<MobStateComponent>(item))
                    continue;
                QueueDel(item);
            }

            _popup.PopupEntity(Loc.GetString("suit-storage-decontamination-super-finish"), ent.Owner, PopupType.LargeCaution);
            _lock.Unlock(ent.Owner, null);
            _entityStorage.OpenStorage(ent.Owner);
            return;
        }

        // Low intensity: wipe forensics (vg13 clean_blood) off each stored item. :514-536.
        foreach (var item in contents)
        {
            if (TryComp<ForensicsComponent>(item, out var forensics))
            {
                forensics.Fibers.Clear();
                forensics.Fingerprints.Clear();
                if (forensics.CanDnaBeCleaned)
                    forensics.DNAs.Clear();
            }
        }

        _popup.PopupEntity(Loc.GetString("suit-storage-decontamination-finish"), ent.Owner);
    }

    /// <summary>The trapped living occupant, if any. vg13 tracks one in <c>occupant</c>.</summary>
    private EntityUid? GetOccupant(EntityStorageComponent storage)
    {
        foreach (var item in storage.Contents.ContainedEntities)
        {
            if (HasComp<MobStateComponent>(item))
                return item;
        }

        return null;
    }

    private void PopupUser(string locKey, EntityUid source, EntityUid? user)
    {
        if (user is { } u)
            _popup.PopupEntity(Loc.GetString(locKey), source, u);
    }
}

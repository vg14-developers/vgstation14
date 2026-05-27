using Content.Server.Medical;
using Content.Shared._VG.Medical.Sleeper;
using Content.Shared.Administration.Logs;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.Database;
using Content.Shared.FixedPoint;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Content.Shared.Power;
using Content.Shared.UserInterface;
using Robust.Shared.Prototypes;

namespace Content.Server._VG.Medical.Sleeper;

/// <summary>
/// Server-side behaviour for the sleeper: actually injects reagents into the
/// patient's bloodstream, runs the UI refresh tick, and applies emag damage.
/// vg13 parity: code/game/machinery/Sleeper.dm.
/// </summary>
public sealed partial class SleeperSystem : SharedSleeperSystem
{
    private static readonly ProtoId<DamageTypePrototype> HeatDamageType = "Heat";
    private static readonly ProtoId<DamageTypePrototype> PoisonDamageType = "Poison";

    [Dependency] private ISharedAdminLogManager _adminLogger = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private HealthAnalyzerSystem _healthAnalyzer = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SleepingSystem _sleeping = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<SleeperComponent>(SleeperUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnBuiOpened);
            subs.Event<SleeperInjectMessage>(OnInjectMessage);
            subs.Event<SleeperEjectMessage>(OnEjectMessage);
            subs.Event<SleeperWakeMessage>(OnWakeMessage);
        });
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<SleeperComponent>();
        while (query.MoveNext(out var uid, out var sleeper))
        {
            // Periodic UI refresh while the UI is open (health updates aren't event-driven).
            if (UI.IsUiOpen(uid, SleeperUiKey.Key))
            {
                sleeper.UiUpdateAccumulator += frameTime;
                if (sleeper.UiUpdateAccumulator >= sleeper.UiUpdateInterval.TotalSeconds)
                {
                    sleeper.UiUpdateAccumulator = 0f;
                    SendUiState((uid, sleeper));
                }
            }

            // Emag damage tick — antagonist content. Only runs with an occupant and only when emagged.
            if (sleeper.Emagged && sleeper.BodyContainer.ContainedEntity is { } occupant)
            {
                sleeper.EmagDamageAccumulator += frameTime;
                if (sleeper.EmagDamageAccumulator >= sleeper.EmagDamageInterval)
                {
                    sleeper.EmagDamageAccumulator = 0f;
                    ApplyEmagDamage(occupant);
                }
            }
            else
            {
                sleeper.EmagDamageAccumulator = 0f;
            }

            // Wake-cycle tick — fires once when the cycle reaches its scheduled end.
            if (sleeper.WakeCycleEndsAt is { } endsAt && Timing.CurTime >= endsAt)
                FinishWakeCycle((uid, sleeper));
        }
    }

    /// <summary>
    /// Tries to inject the requested reagent into the occupant's bloodstream,
    /// respecting the overdose cap (unless emagged). Popups every rejection
    /// path so the medic sees *why* a click did nothing.
    /// </summary>
    public bool TryInject(Entity<SleeperComponent> ent, ProtoId<ReagentPrototype> reagent, FixedPoint2 quantity, EntityUid? actor = null)
    {
        if (quantity <= 0)
            return false;

        if (ent.Comp.BodyContainer.ContainedEntity is not { } patient)
        {
            PopupActor(ent.Owner, actor, "sleeper-popup-no-occupant");
            return false;
        }

        if (!ent.Comp.AvailableReagents.Contains(reagent) || !_proto.HasIndex(reagent))
        {
            PopupActor(ent.Owner, actor, "sleeper-popup-unknown-reagent");
            return false;
        }

        if (!TryComp<BloodstreamComponent>(patient, out var bloodstream)
            || !_solutionContainer.ResolveSolution(patient, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution))
        {
            PopupActor(ent.Owner, actor, "sleeper-popup-no-bloodstream");
            return false;
        }

        var allowed = quantity;
        if (!ent.Comp.Emagged)
        {
            var existing = bloodSolution.GetTotalPrototypeQuantity(reagent);
            var headroom = ent.Comp.OverdoseCap - existing;
            if (headroom <= 0)
            {
                PopupActor(ent.Owner, actor, "sleeper-popup-overdose");
                return false;
            }

            allowed = FixedPoint2.Min(quantity, headroom);
        }

        var injection = new Solution(reagent.Id, allowed);
        if (!_bloodstream.TryAddToBloodstream(patient, injection))
        {
            PopupActor(ent.Owner, actor, "sleeper-popup-no-bloodstream");
            return false;
        }

        SendUiState(ent);
        return true;
    }

    private void PopupActor(EntityUid sleeper, EntityUid? actor, string locKey)
    {
        if (actor.HasValue)
            _popup.PopupEntity(Loc.GetString(locKey), sleeper, actor.Value);
    }

    private void ApplyEmagDamage(EntityUid occupant)
    {
        // Antagonist content — emagged sleepers cook and poison their occupants.
        var damage = new DamageSpecifier();
        if (_proto.TryIndex(HeatDamageType, out var heat))
            damage.DamageDict.Add(heat.ID, 3);
        if (_proto.TryIndex(PoisonDamageType, out var poison))
            damage.DamageDict.Add(poison.ID, 1);

        if (damage.DamageDict.Count == 0)
            return;

        _damageable.TryChangeDamage(occupant, damage, ignoreResistances: false, origin: null);
    }

    private void OnInjectMessage(Entity<SleeperComponent> ent, ref SleeperInjectMessage msg)
    {
        TryInject(ent, msg.Reagent, msg.Quantity, msg.Actor);
    }

    private void OnEjectMessage(Entity<SleeperComponent> ent, ref SleeperEjectMessage msg)
    {
        TryEjectOccupant(ent, msg.Actor);
        SendUiState(ent);
    }

    private void OnWakeMessage(Entity<SleeperComponent> ent, ref SleeperWakeMessage msg)
    {
        TryStartWakeCycle(ent, msg.Actor);
    }

    /// <summary>
    /// Validates the CanWake gating and arms a wake cycle. Popups on every
    /// rejection path so the medic sees why nothing happened.
    /// </summary>
    public bool TryStartWakeCycle(Entity<SleeperComponent> ent, EntityUid? actor = null)
    {
        // Already running — ignore; the BUI hides the button anyway.
        if (ent.Comp.WakeCycleEndsAt != null)
            return false;

        if (ent.Comp.BodyContainer.ContainedEntity is not { } patient)
        {
            PopupActor(ent.Owner, actor, "sleeper-popup-no-occupant");
            return false;
        }

        if (_mobState.IsDead(patient))
        {
            PopupActor(ent.Owner, actor, "sleeper-popup-patient-dead");
            return false;
        }

        if (!HasComp<SleepingComponent>(patient))
        {
            PopupActor(ent.Owner, actor, "sleeper-popup-not-asleep");
            return false;
        }

        ent.Comp.WakeCycleEndsAt = Timing.CurTime + TimeSpan.FromSeconds(ent.Comp.WakeCycleDuration);
        Dirty(ent);

        _adminLogger.Add(LogType.Action, LogImpact.Low,
            $"{ToPrettyString(actor)} started a sleeper wake cycle on {ToPrettyString(patient)} via {ToPrettyString(ent.Owner)}");
        SendUiState(ent);
        return true;
    }

    /// <summary>
    /// Cycle elapsed — flush the configured sedatives, force-wake the patient,
    /// then clear the timer. No-op if the occupant left mid-cycle.
    /// </summary>
    private void FinishWakeCycle(Entity<SleeperComponent> ent)
    {
        ent.Comp.WakeCycleEndsAt = null;
        Dirty(ent);

        var patient = ent.Comp.BodyContainer.ContainedEntity;
        if (patient is not { Valid: true } p)
        {
            SendUiState(ent);
            return;
        }

        if (TryComp<BloodstreamComponent>(p, out var bloodstream)
            && _solutionContainer.ResolveSolution(p, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution))
        {
            foreach (var reagent in ent.Comp.WakeClearsReagents)
            {
                var present = bloodSolution.GetTotalPrototypeQuantity(reagent);
                if (present > 0)
                    _solutionContainer.RemoveReagent(bloodstream.BloodSolution!.Value, reagent.Id, present);
            }
        }

        _sleeping.TryWaking(p, force: true);
        SendUiState(ent);
    }

    private void CancelWakeCycle(Entity<SleeperComponent> ent)
    {
        if (ent.Comp.WakeCycleEndsAt == null)
            return;
        ent.Comp.WakeCycleEndsAt = null;
        Dirty(ent);
    }

    private void OnBuiOpened(Entity<SleeperComponent> ent, ref BoundUIOpenedEvent args)
    {
        // Send the initial state directly — `IsUiOpen` may not yet report true
        // when this event fires, so going through `UpdateUi` (which guards on
        // IsUiOpen) would silently drop the first frame and leave the client
        // staring at the loading placeholder until the next 1s tick.
        SendUiState(ent, force: true);
    }

    protected override void OnOccupantChanged(Entity<SleeperComponent> ent)
    {
        // Eject/insert mid-cycle aborts the wake — there's nothing to wake.
        CancelWakeCycle(ent);
        SendUiState(ent);
    }

    protected override void OnEmagged(Entity<SleeperComponent> ent, ref Content.Shared.Emag.Systems.GotEmaggedEvent args)
    {
        base.OnEmagged(ent, ref args);

        // Refresh open UIs immediately so the medic sees safeties drop without
        // waiting for the 1s tick.
        SendUiState(ent);
    }

    protected override void OnPowerLost(Entity<SleeperComponent> ent, EntityUid? occupant)
    {
        if (occupant is { } o)
            _popup.PopupEntity(Loc.GetString("sleeper-popup-power-loss"), ent.Owner, o);
    }

    private void SendUiState(Entity<SleeperComponent> ent, bool force = false)
    {
        if (!force && !UI.IsUiOpen(ent.Owner, SleeperUiKey.Key))
            return;

        var patient = ent.Comp.BodyContainer.ContainedEntity;
        var health = _healthAnalyzer.GetHealthAnalyzerUiState(patient);
        health.ScanMode = true;

        var bloodstreamReagents = new Dictionary<string, FixedPoint2>();
        if (patient is { } p
            && TryComp<BloodstreamComponent>(p, out var bloodstream)
            && _solutionContainer.ResolveSolution(p, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution))
        {
            // Ship every reagent currently in the bloodstream, not just the
            // sleeper's drug list. Lets the medic see existing tricord, alcohol
            // etc. before deciding what to push next.
            foreach (var reagent in bloodSolution.Contents)
            {
                var id = reagent.Reagent.Prototype;
                if (bloodstreamReagents.TryGetValue(id, out var existing))
                    bloodstreamReagents[id] = existing + reagent.Quantity;
                else
                    bloodstreamReagents[id] = reagent.Quantity;
            }
        }

        // ReagentCategories is keyed by ProtoId<ReagentPrototype>; serialize as
        // plain string→string so the client doesn't need the prototype index.
        var categories = new Dictionary<string, string>(ent.Comp.ReagentCategories.Count);
        foreach (var (id, category) in ent.Comp.ReagentCategories)
            categories[id.Id] = category;

        var msg = new SleeperUserMessage(
            health,
            patient.HasValue,
            patient.HasValue && HasComp<SleepingComponent>(patient.Value),
            patient.HasValue && _mobState.IsDead(patient.Value),
            ent.Comp.Emagged,
            ent.Comp.OverdoseCap,
            ent.Comp.AvailableReagents,
            categories,
            bloodstreamReagents,
            ent.Comp.WakeCycleEndsAt,
            ent.Comp.WakeCycleDuration);

        UI.ServerSendUiMessage(ent.Owner, SleeperUiKey.Key, msg);
    }
}

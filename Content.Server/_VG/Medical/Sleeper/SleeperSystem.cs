using Content.Server.Medical;
using Content.Shared._VG.Medical.Sleeper;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body.Components;
using Content.Shared.Body.Systems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Popups;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.Server._VG.Medical.Sleeper;

/// <summary>
/// Server-side behaviour for the sleeper: actually injects reagents into the
/// patient's bloodstream, runs the UI refresh tick, and applies emag damage.
/// vg13 parity: code/game/machinery/Sleeper.dm.
/// </summary>
public sealed class SleeperSystem : SharedSleeperSystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private HealthAnalyzerSystem _healthAnalyzer = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedBloodstreamSystem _bloodstream = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private SleepingSystem _sleeping = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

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
                    UpdateUi((uid, sleeper));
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
        }
    }

    /// <summary>
    /// Tries to inject the requested reagent into the occupant's bloodstream,
    /// respecting the overdose cap (unless emagged).
    /// </summary>
    public bool TryInject(Entity<SleeperComponent> ent, ProtoId<ReagentPrototype> reagent, FixedPoint2 quantity, EntityUid? actor = null)
    {
        if (quantity <= 0)
            return false;

        if (ent.Comp.BodyContainer.ContainedEntity is not { } patient)
            return false;

        if (!ent.Comp.AvailableReagents.Contains(reagent))
            return false;

        if (!_proto.HasIndex(reagent))
            return false;

        if (!TryComp<BloodstreamComponent>(patient, out var bloodstream))
            return false;

        if (!_solutionContainer.ResolveSolution(patient, bloodstream.BloodSolutionName,
                ref bloodstream.BloodSolution, out var bloodSolution))
            return false;

        var allowed = quantity;
        if (!ent.Comp.Emagged)
        {
            var existing = bloodSolution.GetTotalPrototypeQuantity(reagent);
            var headroom = ent.Comp.OverdoseCap - existing;
            if (headroom <= 0)
            {
                if (actor.HasValue)
                    _popup.PopupEntity(Loc.GetString("sleeper-popup-overdose"), ent.Owner, actor.Value);
                return false;
            }

            allowed = FixedPoint2.Min(quantity, headroom);
        }

        var injection = new Solution(reagent.Id, allowed);
        if (!_bloodstream.TryAddToBloodstream(patient, injection))
            return false;

        UpdateUi(ent);
        return true;
    }

    private void ApplyEmagDamage(EntityUid occupant)
    {
        // Antagonist content — emagged sleepers cook and poison their occupants.
        var damage = new DamageSpecifier();
        if (_proto.TryIndex<DamageTypePrototype>("Heat", out var heat))
            damage.DamageDict.Add(heat.ID, 3);
        if (_proto.TryIndex<DamageTypePrototype>("Poison", out var poison))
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
        UpdateUi(ent);
    }

    private void OnWakeMessage(Entity<SleeperComponent> ent, ref SleeperWakeMessage msg)
    {
        if (ent.Comp.BodyContainer.ContainedEntity is not { } patient)
            return;

        _sleeping.TryWaking(patient, force: true, user: msg.Actor);
        UpdateUi(ent);
    }

    private void OnBuiOpened(Entity<SleeperComponent> ent, ref BoundUIOpenedEvent args)
    {
        UpdateUi(ent);
    }

    protected override void OnOccupantChanged(Entity<SleeperComponent> ent)
    {
        UpdateUi(ent);
    }

    private void UpdateUi(Entity<SleeperComponent> ent)
    {
        if (!UI.IsUiOpen(ent.Owner, SleeperUiKey.Key))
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
            foreach (var reagent in ent.Comp.AvailableReagents)
            {
                var qty = bloodSolution.GetTotalPrototypeQuantity(reagent);
                if (qty > 0)
                    bloodstreamReagents[reagent] = qty;
            }
        }

        var msg = new SleeperUserMessage(
            health,
            patient.HasValue,
            ent.Comp.Emagged,
            ent.Comp.OverdoseCap,
            new List<ProtoId<ReagentPrototype>>(ent.Comp.AvailableReagents),
            bloodstreamReagents);

        _ui.ServerSendUiMessage(ent.Owner, SleeperUiKey.Key, msg);
    }
}

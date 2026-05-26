using System.Linq;
using Content.Server.Power.EntitySystems;
using Content.Shared._VG.Chemistry;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Emag.Components;
using Content.Shared.Emag.Systems;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Interaction;
using Content.Shared.Storage;
using Content.Shared.Storage.EntitySystems;

namespace Content.Server._VG.Chemistry;

/// <summary>
/// Manages the energy pool and emag-unlock behaviour for chemical dispensers.
/// Parity with vgstation13's <c>chem_dispenser.dm</c> energy system.
/// </summary>
public sealed partial class ChemDispenserEnergySystem : EntitySystem
{
    [Dependency] private EmagSystem _emag = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Gate transfers originating from reagent containers stored inside the dispenser.
        SubscribeLocalEvent<DrainableSolutionComponent, SolutionTransferAttemptEvent>(OnTransferAttempt);

        // Auto-refill jugs after a successful dispense so the per-jug reserve is
        // effectively infinite — gameplay is gated entirely by the energy pool.
        // SolutionTransferredEvent is raised on the TARGET (the beaker), which carries
        // RefillableSolutionComponent, so we subscribe there and look at args.From.
        SubscribeLocalEvent<RefillableSolutionComponent, SolutionTransferredEvent>(OnSolutionTransferred);

        // Intercept emag interactions BEFORE StorageSystem rejects the emag via
        // the ChemDispensable whitelist. Storage's OnInteractUsing marks the event
        // handled even on whitelist failure, which prevents AfterInteractEvent (and
        // therefore EmagSystem.OnAfterInteract) from ever firing.
        SubscribeLocalEvent<ChemDispenserEnergyComponent, InteractUsingEvent>(
            OnInteractUsing,
            before: new[] { typeof(SharedStorageSystem) });

        // Emag effect — fires once TryEmagEffect routes through here.
        SubscribeLocalEvent<ChemDispenserEnergyComponent, GotEmaggedEvent>(OnEmagged);

        // Examine description hint when the dispenser has been emagged.
        SubscribeLocalEvent<ChemDispenserEnergyComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<ChemDispenserEnergyComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Emagged)
            args.PushMarkup(Loc.GetString("vg-chem-dispenser-examine-emagged"));
    }

    /// <summary>
    /// Gates every solution transfer whose SOURCE entity is stored inside a
    /// dispenser that has a <see cref="ChemDispenserEnergyComponent"/>. Cancels with
    /// a localised popup when the energy pool is empty. The energy deduction itself
    /// happens in <see cref="OnSolutionTransferred"/>, since the proportional cost
    /// (1 energy per 10u) depends on the actual amount transferred (which may be
    /// less than the player-selected amount when the beaker is nearly full).
    /// </summary>
    private void OnTransferAttempt(Entity<DrainableSolutionComponent> source, ref SolutionTransferAttemptEvent args)
    {
        // Only gate when this entity is the SOURCE of the transfer.
        // The output beaker also has DrainableSolutionComponent and is also
        // parented to the dispenser entity, so we must check args.From to avoid
        // double-gating or incorrectly gating the target side.
        if (source.Owner != args.From)
            return;

        // Reagent containers stored in StorageComponent are transform-parented
        // to the storage entity, which in this case is the dispenser.
        var parentUid = Transform(source.Owner).ParentUid;
        if (!TryComp<ChemDispenserEnergyComponent>(parentUid, out var energy))
            return;

        if (energy.Energy > 0f)
            return;

        // No energy — cancel the transfer and show a reason in the popup.
        args.Cancel(Loc.GetString("vg-chem-dispenser-no-energy"));
    }

    /// <summary>
    /// Refills the source container back to its <see cref="Solution.MaxVolume"/>
    /// after every successful transfer, but only when the source is parented to a
    /// dispenser carrying a <see cref="ChemDispenserEnergyComponent"/>. Effectively
    /// makes the per-chem reserve infinite — gameplay is gated by the energy pool,
    /// matching vg13's "dispensable_reagents" model.
    /// </summary>
    private void OnSolutionTransferred(Entity<RefillableSolutionComponent> ent, ref SolutionTransferredEvent args)
    {
        var parentUid = Transform(args.From).ParentUid;
        if (!TryComp<ChemDispenserEnergyComponent>(parentUid, out var energy))
            return;

        // Deduct energy proportional to what was actually dispensed (1 energy per
        // <see cref="ChemDispenserEnergyComponent.UnitsPerEnergy"/> units). Floor
        // at 0 to absorb any rounding error from the upstream amount clamp.
        if (args.Amount > FixedPoint2.Zero && energy.UnitsPerEnergy > 0f)
        {
            var cost = args.Amount.Float() / energy.UnitsPerEnergy;
            energy.Energy = MathF.Max(energy.Energy - cost, 0f);
            Dirty(parentUid, energy);
        }

        if (!_solution.TryGetDrainableSolution(args.From, out var src, out var solution))
            return;

        var deficit = solution.MaxVolume - solution.Volume;
        if (deficit <= 0)
            return;

        // Refill the dominant reagent. For stock single-reagent jugs this just
        // tops up the original reagent; for emag-inserted custom containers it
        // refills whatever reagent dominates the current mix.
        if (solution.Contents.Count == 0)
            return;

        var dominant = solution.Contents.MaxBy(r => r.Quantity).Reagent;
        _solution.TryAddReagent(src.Value, dominant, deficit, out _);
    }

    /// <summary>
    /// Routes a clicked-with-emag interaction directly through EmagSystem so the
    /// dispenser's storage whitelist doesn't reject the cryptographic sequencer first.
    /// </summary>
    private void OnInteractUsing(Entity<ChemDispenserEnergyComponent> ent, ref InteractUsingEvent args)
    {
        if (args.Handled)
            return;

        if (!HasComp<EmagComponent>(args.Used))
            return;

        // Run the emag flow inline. Consume the click regardless of whether the
        // emag succeeded (e.g. out of charges, already emagged) so storage never
        // sees this interaction.
        _emag.TryEmagEffect(args.Used, args.User, ent.Owner);
        args.Handled = true;
    }

    private void OnEmagged(Entity<ChemDispenserEnergyComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_emag.CompareFlag(args.Type, EmagType.Interaction))
            return;

        // Already emagged — reject without consuming an emag charge.
        if (ent.Comp.Emagged)
            return;

        ent.Comp.Emagged = true;
        Dirty(ent.Owner, ent.Comp);

        // Remove the storage whitelist so any reagent container can be inserted,
        // mirroring vg13's emag_act behaviour.
        if (TryComp<StorageComponent>(ent.Owner, out var storage))
        {
            storage.Whitelist = null;
            Dirty(ent.Owner, storage);
        }

        args.Handled = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ChemDispenserEnergyComponent>();
        while (query.MoveNext(out var uid, out var energy))
        {
            if (energy.Energy >= energy.MaxEnergy)
                continue;

            // Only recharge when powered.
            if (!this.IsPowered(uid, EntityManager))
                continue;

            energy.RechargeAccumulator += frameTime;

            // Emit whole recharge cycles. vg13 cadence: 2 energy every 34 seconds.
            if (energy.RechargeAccumulator >= energy.RechargeIntervalSeconds)
            {
                var cycles = MathF.Floor(energy.RechargeAccumulator / energy.RechargeIntervalSeconds);
                energy.RechargeAccumulator -= cycles * energy.RechargeIntervalSeconds;
                energy.Energy = MathF.Min(energy.Energy + energy.RechargeAmount * cycles, energy.MaxEnergy);
                Dirty(uid, energy);
            }
        }
    }
}

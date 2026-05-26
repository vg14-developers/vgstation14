using Content.Server.Chemistry.Components;
using Content.Server.Power.Components;
using Content.Server.Power.EntitySystems;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Emag.Systems;
using Content.Shared.Storage;

namespace Content.Server._VG.Chemistry;

/// <summary>
/// Manages the energy pool and emag-unlock behaviour for chemical dispensers.
/// Parity with vgstation13's <c>chem_dispenser.dm</c> energy system.
/// </summary>
public sealed partial class ChemDispenserEnergySystem : EntitySystem
{
    [Dependency] private EmagSystem _emag = default!;

    public override void Initialize()
    {
        base.Initialize();

        // Automatically attach ChemDispenserEnergyComponent to powered reagent
        // dispensers on map init — additive, no upstream YAML edits needed.
        // Subscribing to MapInitEvent (not ComponentInit) keeps PrototypeSaveTest
        // happy: prototypes spawned into an uninitialised map don't run MapInit,
        // so the spawned entity's component set still matches the prototype.
        SubscribeLocalEvent<ReagentDispenserComponent, MapInitEvent>(OnReagentDispenserInit);

        // Gate transfers originating from reagent containers stored inside the dispenser.
        SubscribeLocalEvent<DrainableSolutionComponent, SolutionTransferAttemptEvent>(OnTransferAttempt);

        // Emag handling.
        SubscribeLocalEvent<ChemDispenserEnergyComponent, GotEmaggedEvent>(OnEmagged);
    }

    /// <summary>
    /// Adds <see cref="ChemDispenserEnergyComponent"/> to any powered reagent dispenser on
    /// map init, so the energy pool is present without editing upstream YAML.
    /// </summary>
    private void OnReagentDispenserInit(Entity<ReagentDispenserComponent> ent, ref MapInitEvent args)
    {
        // Only apply to powered dispensers (chem dispensers have ApcPowerReceiverComponent;
        // hand-held or unpowered variants do not).
        if (!HasComp<ApcPowerReceiverComponent>(ent.Owner))
            return;

        EnsureComp<ChemDispenserEnergyComponent>(ent.Owner);
    }

    /// <summary>
    /// Intercepts every solution transfer whose SOURCE entity is stored inside a
    /// dispenser that has a <see cref="ChemDispenserEnergyComponent"/>.
    /// If energy is zero the transfer is cancelled with a localised reason string.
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

        if (energy.Energy >= energy.DispenseCost)
        {
            energy.Energy -= energy.DispenseCost;
            // No Dirty() — ChemDispenserEnergyComponent is server-only;
            // it gates server-side transfer logic and has no client-visible state.
            return;
        }

        // No energy — cancel the transfer and show a reason in the popup.
        args.Cancel(Loc.GetString("vg-chem-dispenser-no-energy"));
    }

    private void OnEmagged(Entity<ChemDispenserEnergyComponent> ent, ref GotEmaggedEvent args)
    {
        if (!_emag.CompareFlag(args.Type, EmagType.Interaction))
            return;

        // Already emagged — reject without consuming an emag charge.
        if (ent.Comp.Emagged)
            return;

        ent.Comp.Emagged = true;
        // No Dirty() on the energy component — it is server-only state.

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

            // Recharge in whole-second increments to avoid float precision drift.
            if (energy.RechargeAccumulator >= 1f)
            {
                var ticks = MathF.Floor(energy.RechargeAccumulator);
                energy.RechargeAccumulator -= ticks;
                energy.Energy = MathF.Min(energy.Energy + energy.RechargeRate * ticks, energy.MaxEnergy);
                // No Dirty() — server-only component.
            }
        }
    }
}
